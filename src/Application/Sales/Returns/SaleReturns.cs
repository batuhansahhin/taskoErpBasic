using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Finance.FinanceDocuments;
using Tasko.Application.Inventory;
using Tasko.Application.Parties;
using Tasko.Domain.Enums;
using Tasko.Domain.Exceptions;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Returns;

public class ReturnableSaleDto
{
    public int Id { get; init; }

    public string DocumentNo { get; init; } = string.Empty;

    public StockDocumentType DocumentType { get; init; }

    public DateOnly DocumentDate { get; init; }

    /// <summary>Mağaza, Vitrin veya pazaryeri adı.</summary>
    public string Channel { get; init; } = string.Empty;

    public string? OrderNumber { get; init; }

    public string CustomerName { get; init; } = string.Empty;

    public decimal Total { get; init; }
}

public class SaleReturnSourceDto
{
    public int SaleDocumentId { get; init; }

    public string DocumentNo { get; init; } = string.Empty;

    public StockDocumentType DocumentType { get; init; }

    public DateOnly DocumentDate { get; init; }

    public int WarehouseId { get; init; }

    public string? OrderNumber { get; init; }

    /// <summary>İade alacağının yazılacağı cari; satış cariye yazılmadıysa boş.</summary>
    public string? CustomerName { get; init; }

    public decimal ChargedTotal { get; init; }

    public decimal CreditedSoFar { get; init; }

    public IReadOnlyList<SaleReturnLineDto> Lines { get; init; } = [];
}

public class SaleReturnLineDto
{
    public int StockCardId { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public bool IsService { get; init; }

    public decimal Sold { get; init; }

    public decimal Returned { get; init; }

    public decimal Remaining { get; init; }

    /// <summary>İade birim tutarı: satış fiyatı, kargo ve indirim oransal dağıtılmış (KDV dahil).</summary>
    public decimal UnitPrice { get; init; }
}

public class SaleReturnResultDto
{
    public int DocumentId { get; init; }

    public string DocumentNo { get; init; } = string.Empty;

    public decimal Credit { get; init; }

    public decimal CommissionRefund { get; init; }
}

/// <summary>İade alınabilecek işlenmiş satışlar: mağaza, vitrin ve pazaryeri; tamamı iade edilenler listelenmez.</summary>
[Authorize(Roles = RoleSets.StockMovements)]
public record GetReturnableSalesQuery(string? Search = null) : IRequest<IReadOnlyList<ReturnableSaleDto>>;

[Authorize(Roles = RoleSets.StockMovements)]
public record GetSaleReturnSourceQuery(int SaleDocumentId) : IRequest<SaleReturnSourceDto>;

/// <summary>Sprint 9.1: satış belgesine bağlı iade fişi; stok girişi ve satışın müşterisine iade alacağı.</summary>
[Authorize(Roles = RoleSets.StockMovements)]
public record CreateSaleReturnCommand : IRequest<SaleReturnResultDto>
{
    public int SaleDocumentId { get; init; }

    /// <summary>Boşsa satışın deposu.</summary>
    public int? WarehouseId { get; init; }

    public DateOnly? DocumentDate { get; init; }

    /// <summary>Hasarlı ürün stoğa girer ve aynı anda fire çıkışıyla düşer; müşteri yine iade alacağı alır.</summary>
    public bool IsDamaged { get; init; }

    public string? Note { get; init; }

    public List<SaleReturnLineInput> Lines { get; init; } = [];
}

public class CreateSaleReturnCommandValidator : AbstractValidator<CreateSaleReturnCommand>
{
    public CreateSaleReturnCommandValidator()
    {
        RuleFor(command => command.SaleDocumentId).GreaterThan(0).WithMessage("Satış belgesi seçin.");
        RuleFor(command => command.Lines).NotEmpty().WithMessage("İade edilecek satır seçin.");
        RuleForEach(command => command.Lines).ChildRules(line =>
        {
            line.RuleFor(item => item.StockCardId).GreaterThan(0).WithMessage("Kart seçin.");
            line.RuleFor(item => item.Quantity).GreaterThanOrEqualTo(0).WithMessage("Miktar negatif olamaz.");
        });
        RuleFor(command => command.Note).MaximumLength(200);
    }
}

public class GetReturnableSalesQueryHandler : IRequestHandler<GetReturnableSalesQuery, IReadOnlyList<ReturnableSaleDto>>
{
    private const int Limit = 50;
    private readonly IApplicationDbContext _context;

    public GetReturnableSalesQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<ReturnableSaleDto>> Handle(GetReturnableSalesQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var query = _context.StockDocuments.AsNoTracking()
            .Where(document => document.CompanyId == companyId
                && document.Status == DocumentStatus.Posted
                && (document.DocumentType == StockDocumentType.StoreSale || document.DocumentType == StockDocumentType.MarketplaceSale));
        var search = request.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(document => document.DocumentNo.Contains(search)
                || _context.MarketplaceOrders.Any(order => order.StockDocumentId == document.Id
                    && (order.OrderNumber.Contains(search) || order.CustomerName.Contains(search)))
                || _context.Customers.Any(customer => customer.Id == document.CustomerId && customer.Name.Contains(search)));
        }

        var rows = await query
            .OrderByDescending(document => document.DocumentDate)
            .ThenByDescending(document => document.Id)
            .Take(Limit * 2)
            .Select(document => new
            {
                document.Id,
                document.DocumentNo,
                document.DocumentType,
                document.DocumentDate,
                Order = _context.MarketplaceOrders
                    .Where(order => order.StockDocumentId == document.Id)
                    .Select(order => new { order.OrderNumber, order.CustomerName, order.Channel })
                    .FirstOrDefault(),
                CustomerName = _context.Customers.Where(customer => customer.Id == document.CustomerId).Select(customer => customer.Name).FirstOrDefault(),
                Lines = document.Lines.Select(line => new { line.StockCardId, line.Quantity, line.UnitPrice }).ToList()
            })
            .ToListAsync(cancellationToken);

        var ids = rows.Select(row => row.Id).ToList();
        var returned = (await _context.StockDocumentLines.AsNoTracking()
                .Where(line => line.StockDocument.SourceDocumentId != null
                    && ids.Contains(line.StockDocument.SourceDocumentId.Value)
                    && line.StockDocument.DocumentType == StockDocumentType.ReturnIn
                    && line.StockDocument.Status == DocumentStatus.Posted)
                .Select(line => new { SaleId = line.StockDocument.SourceDocumentId!.Value, line.Quantity })
                .ToListAsync(cancellationToken))
            .GroupBy(line => line.SaleId)
            .ToDictionary(group => group.Key, group => group.Sum(line => line.Quantity));

        return rows
            .Where(row => row.Lines.Sum(line => line.Quantity) > returned.GetValueOrDefault(row.Id))
            .Take(Limit)
            .Select(row => new ReturnableSaleDto
            {
                Id = row.Id,
                DocumentNo = row.DocumentNo,
                DocumentType = row.DocumentType,
                DocumentDate = row.DocumentDate,
                Channel = row.Order is null ? "Mağaza" : ChannelName(row.Order.Channel),
                OrderNumber = row.Order?.OrderNumber,
                CustomerName = row.Order?.CustomerName ?? row.CustomerName ?? string.Empty,
                Total = decimal.Round(row.Lines.Sum(line => line.Quantity * line.UnitPrice), 2, MidpointRounding.AwayFromZero)
            })
            .ToList();
    }

    internal static string ChannelName(SalesChannel channel) => channel switch
    {
        SalesChannel.B2C => "Vitrin",
        SalesChannel.Trendyol => "Trendyol",
        SalesChannel.Hepsiburada => "Hepsiburada",
        SalesChannel.Ciceksepeti => "Çiçeksepeti",
        _ => channel.ToString()
    };
}

public class GetSaleReturnSourceQueryHandler : IRequestHandler<GetSaleReturnSourceQuery, SaleReturnSourceDto>
{
    private readonly IApplicationDbContext _context;

    public GetSaleReturnSourceQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<SaleReturnSourceDto> Handle(GetSaleReturnSourceQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var source = await SaleReturnPosting.LoadAsync(_context, companyId, request.SaleDocumentId, cancellationToken);
        var customerName = source.CustomerId is int id
            ? await _context.Customers.AsNoTracking().Where(customer => customer.Id == id).Select(customer => customer.Name).SingleOrDefaultAsync(cancellationToken)
            : null;
        var factor = source.PriceFactor;
        return new SaleReturnSourceDto
        {
            SaleDocumentId = source.Sale.Id,
            DocumentNo = source.Sale.DocumentNo,
            DocumentType = source.Sale.DocumentType,
            DocumentDate = source.Sale.DocumentDate,
            WarehouseId = source.Sale.WarehouseId,
            OrderNumber = source.Order?.OrderNumber,
            CustomerName = customerName,
            ChargedTotal = source.ChargedTotal,
            CreditedSoFar = source.CreditedSoFar,
            Lines = source.Lines.Select(line => new SaleReturnLineDto
            {
                StockCardId = line.StockCardId,
                Code = line.Code,
                Name = line.Name,
                IsService = line.IsService,
                Sold = line.Sold,
                Returned = line.Returned,
                Remaining = line.Remaining,
                UnitPrice = decimal.Round(line.UnitPrice * factor, 2, MidpointRounding.AwayFromZero)
            }).ToList()
        };
    }
}

public class CreateSaleReturnCommandHandler : IRequestHandler<CreateSaleReturnCommand, SaleReturnResultDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IStockPostingService _stockPosting;
    private readonly IPartyLedgerService _ledger;
    private readonly IFinancePostingService _financePosting;
    private readonly TimeProvider _timeProvider;

    public CreateSaleReturnCommandHandler(
        IApplicationDbContext context,
        IStockPostingService stockPosting,
        IPartyLedgerService ledger,
        IFinancePostingService financePosting,
        TimeProvider timeProvider)
    {
        _context = context;
        _stockPosting = stockPosting;
        _ledger = ledger;
        _financePosting = financePosting;
        _timeProvider = timeProvider;
    }

    public async Task<SaleReturnResultDto> Handle(CreateSaleReturnCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var date = request.DocumentDate ?? DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime);
        SaleReturnPosted? posted = null;
        try
        {
            await _context.ExecuteInTransactionAsync(async ct =>
            {
                var source = await SaleReturnPosting.LoadAsync(_context, companyId, request.SaleDocumentId, ct);
                var warehouseId = request.WarehouseId ?? source.Sale.WarehouseId;
                if (!await _context.Warehouses.AnyAsync(warehouse => warehouse.Id == warehouseId && warehouse.CompanyId == companyId, ct))
                {
                    throw new ValidationException([new ValidationFailure(nameof(request.WarehouseId), "Depo bulunamadı.")]);
                }

                posted = await SaleReturnPosting.PostAsync(
                    _context, _stockPosting, _ledger, _financePosting, source, request.Lines, warehouseId,
                    request.IsDamaged, date, request.Note, ct);
                if (source.Order is { Channel: SalesChannel.B2C, ReturnRequested: true } order)
                {
                    order.ReturnRequested = false;
                    order.ReturnRequestNote = null;
                    order.ReturnRequestedAt = null;
                }

                await _context.SaveChangesAsync(ct);
            }, cancellationToken);
        }
        catch (DocumentPostingException ex)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Lines), ex.Message)]);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Lines), "Stok başka bir işlemle değişti. Yeniden deneyin.")]);
        }

        return new SaleReturnResultDto
        {
            DocumentId = posted!.Document.Id,
            DocumentNo = posted.Document.DocumentNo,
            Credit = posted.Credit,
            CommissionRefund = posted.CommissionRefund
        };
    }
}
