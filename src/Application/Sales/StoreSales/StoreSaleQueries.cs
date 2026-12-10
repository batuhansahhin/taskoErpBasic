using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.StoreSales;

public class StoreSaleListItemDto
{
    public int Id { get; init; }

    public string DocumentNo { get; init; } = string.Empty;

    public DateOnly DocumentDate { get; init; }

    public DocumentStatus Status { get; init; }

    public string WarehouseName { get; init; } = string.Empty;

    public string CustomerName { get; init; } = string.Empty;

    public bool IsRetailCustomer { get; init; }

    public int LineCount { get; init; }

    public decimal Total { get; init; }

    public decimal VatTotal { get; init; }

    public decimal CashAmount { get; init; }

    public decimal CardAmount { get; init; }

    public decimal CreditAmount { get; init; }
}

public class StoreSaleLineDto
{
    public int StockCardId { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string UnitCode { get; init; } = string.Empty;

    public bool IsService { get; init; }

    public decimal Quantity { get; init; }

    public decimal UnitPrice { get; init; }

    public decimal VatRate { get; init; }

    public decimal VatAmount { get; init; }

    public decimal LineTotal { get; init; }

    public string? Note { get; init; }
}

public class StoreSalePaymentDto
{
    public PaymentMethod Method { get; init; }

    public decimal Amount { get; init; }

    public int? CashAccountId { get; init; }

    public int? BankAccountId { get; init; }

    public string? AccountName { get; init; }
}

public class StoreSaleDetailDto
{
    public int Id { get; init; }

    public string DocumentNo { get; init; } = string.Empty;

    public DateOnly DocumentDate { get; init; }

    public DocumentStatus Status { get; init; }

    public int WarehouseId { get; init; }

    public int? CustomerId { get; init; }

    public string CustomerName { get; init; } = string.Empty;

    public bool IsRetailCustomer { get; init; }

    public string? Description { get; init; }

    public decimal Total { get; init; }

    public decimal VatTotal { get; init; }

    public IReadOnlyList<StoreSaleLineDto> Lines { get; init; } = [];

    public IReadOnlyList<StoreSalePaymentDto> Payments { get; init; } = [];

    /// <summary>Nakit/kart ödemeden otomatik oluşan tahsilat fişleri.</summary>
    public IReadOnlyList<string> CollectionDocumentNos { get; init; } = [];
}

/// <summary>Satış ekranında eklenecek stok veya hizmet kartı; fiyat ve KDV karttan.</summary>
public class StoreSaleItemDto
{
    public int StockCardId { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string? Barcode { get; init; }

    public string UnitCode { get; init; } = string.Empty;

    public bool IsService { get; init; }

    public decimal UnitPrice { get; init; }

    public decimal VatRate { get; init; }

    /// <summary>Seçilen depodaki miktar; hizmette boş.</summary>
    public decimal? Available { get; init; }

    /// <summary>Barkod veya kod birebir eşleşti: ekran satırı doğrudan ekler.</summary>
    public bool ExactMatch { get; init; }
}

public record StoreSaleOption(int Id, string Code, string Name);

public class StoreSaleFormDto
{
    public IReadOnlyList<StoreSaleOption> Warehouses { get; init; } = [];

    public IReadOnlyList<StoreSaleOption> CashAccounts { get; init; } = [];

    public IReadOnlyList<StoreSaleOption> BankAccounts { get; init; } = [];

    /// <summary>Aktif müşteriler (Perakende Müşteri hariç); veresiye için.</summary>
    public IReadOnlyList<StoreSaleOption> Customers { get; init; } = [];

    public int? DefaultWarehouseId { get; init; }

    public int? DefaultCashAccountId { get; init; }

    public int? DefaultBankAccountId { get; init; }
}

[Authorize(Roles = RoleSets.StoreSales)]
public record GetStoreSalesQuery : IRequest<IReadOnlyList<StoreSaleListItemDto>>;

[Authorize(Roles = RoleSets.StoreSales)]
public record GetStoreSaleQuery(int Id) : IRequest<StoreSaleDetailDto>;

[Authorize(Roles = RoleSets.StoreSales)]
public record SearchStoreSaleItemsQuery(string Term, int? WarehouseId) : IRequest<IReadOnlyList<StoreSaleItemDto>>;

[Authorize(Roles = RoleSets.StoreSales)]
public record GetStoreSaleFormQuery : IRequest<StoreSaleFormDto>;

internal static class StoreSaleTotals
{
    public static decimal LineTotal(StockDocumentLine line) => decimal.Round(line.Quantity * line.UnitPrice, 2, MidpointRounding.AwayFromZero);
}

public class GetStoreSalesQueryHandler : IRequestHandler<GetStoreSalesQuery, IReadOnlyList<StoreSaleListItemDto>>
{
    private readonly IApplicationDbContext _context;

    public GetStoreSalesQueryHandler(IApplicationDbContext context) => _context = context;

    public async Task<IReadOnlyList<StoreSaleListItemDto>> Handle(GetStoreSalesQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        // SQLite decimal toplamı desteklemediği için tutarlar bellekte hesaplanır.
        var sales = await _context.StockDocuments.AsNoTracking()
            .Include(d => d.Lines)
            .Include(d => d.Payments)
            .Include(d => d.Warehouse)
            .Where(d => d.CompanyId == companyId && d.DocumentType == StockDocumentType.StoreSale)
            .OrderByDescending(d => d.DocumentDate).ThenByDescending(d => d.Id)
            .ToListAsync(cancellationToken);
        var customerIds = sales.Where(s => s.CustomerId is not null).Select(s => s.CustomerId!.Value).Distinct().ToList();
        var customers = await _context.Customers.AsNoTracking()
            .Where(c => customerIds.Contains(c.Id))
            .Select(c => new { c.Id, c.Name, c.IsRetailDefault })
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        return sales.Select(sale =>
        {
            var customer = sale.CustomerId is int id ? customers.GetValueOrDefault(id) : null;
            return new StoreSaleListItemDto
            {
                Id = sale.Id,
                DocumentNo = sale.DocumentNo,
                DocumentDate = sale.DocumentDate,
                Status = sale.Status,
                WarehouseName = sale.Warehouse.Name,
                CustomerName = customer?.Name ?? string.Empty,
                IsRetailCustomer = customer?.IsRetailDefault ?? false,
                LineCount = sale.Lines.Count,
                Total = sale.Lines.Sum(StoreSaleTotals.LineTotal),
                VatTotal = sale.Lines.Sum(line => line.VatAmount),
                CashAmount = sale.Payments.Where(p => p.Method == PaymentMethod.Cash).Sum(p => p.Amount),
                CardAmount = sale.Payments.Where(p => p.Method == PaymentMethod.Card).Sum(p => p.Amount),
                CreditAmount = sale.Payments.Where(p => p.Method == PaymentMethod.Credit).Sum(p => p.Amount)
            };
        }).ToList();
    }
}

public class GetStoreSaleQueryHandler : IRequestHandler<GetStoreSaleQuery, StoreSaleDetailDto>
{
    private readonly IApplicationDbContext _context;

    public GetStoreSaleQueryHandler(IApplicationDbContext context) => _context = context;

    public async Task<StoreSaleDetailDto> Handle(GetStoreSaleQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var sale = await _context.StockDocuments.AsNoTracking()
            .Include(d => d.Lines).ThenInclude(line => line.StockCard)
            .Include(d => d.Payments).ThenInclude(payment => payment.CashAccount)
            .Include(d => d.Payments).ThenInclude(payment => payment.BankAccount)
            .SingleOrDefaultAsync(d => d.Id == request.Id && d.CompanyId == companyId && d.DocumentType == StockDocumentType.StoreSale, cancellationToken);
        Guard.Against.NotFound(request.Id, sale);

        var customer = sale.CustomerId is int customerId
            ? await _context.Customers.AsNoTracking().Where(c => c.Id == customerId).Select(c => new { c.Name, c.IsRetailDefault }).SingleOrDefaultAsync(cancellationToken)
            : null;
        var collections = await _context.FinanceDocuments.AsNoTracking()
            .Where(d => d.SourceStockDocumentId == sale.Id)
            .OrderBy(d => d.Id)
            .Select(d => d.DocumentNo)
            .ToListAsync(cancellationToken);

        return new StoreSaleDetailDto
        {
            Id = sale.Id,
            DocumentNo = sale.DocumentNo,
            DocumentDate = sale.DocumentDate,
            Status = sale.Status,
            WarehouseId = sale.WarehouseId,
            CustomerId = customer?.IsRetailDefault == true ? null : sale.CustomerId,
            CustomerName = customer?.Name ?? string.Empty,
            IsRetailCustomer = customer?.IsRetailDefault ?? false,
            Description = sale.Description,
            Total = sale.Lines.Sum(StoreSaleTotals.LineTotal),
            VatTotal = sale.Lines.Sum(line => line.VatAmount),
            Lines = sale.Lines.OrderBy(line => line.Id).Select(line => new StoreSaleLineDto
            {
                StockCardId = line.StockCardId,
                Code = line.StockCard.Code,
                Name = line.StockCard.Name,
                UnitCode = line.StockCard.UnitCode,
                IsService = line.IsService,
                Quantity = line.Quantity,
                UnitPrice = line.UnitPrice,
                VatRate = line.VatRate,
                VatAmount = line.VatAmount,
                LineTotal = StoreSaleTotals.LineTotal(line),
                Note = line.Note
            }).ToList(),
            Payments = sale.Payments.OrderBy(payment => payment.Id).Select(payment => new StoreSalePaymentDto
            {
                Method = payment.Method,
                Amount = payment.Amount,
                CashAccountId = payment.CashAccountId,
                BankAccountId = payment.BankAccountId,
                AccountName = payment.CashAccount?.Name ?? payment.BankAccount?.Name
            }).ToList(),
            CollectionDocumentNos = collections
        };
    }
}

public class SearchStoreSaleItemsQueryHandler : IRequestHandler<SearchStoreSaleItemsQuery, IReadOnlyList<StoreSaleItemDto>>
{
    private const int Limit = 20;

    private readonly IApplicationDbContext _context;

    public SearchStoreSaleItemsQueryHandler(IApplicationDbContext context) => _context = context;

    public async Task<IReadOnlyList<StoreSaleItemDto>> Handle(SearchStoreSaleItemsQuery request, CancellationToken cancellationToken)
    {
        var term = request.Term.Trim();
        if (term.Length == 0)
        {
            return [];
        }

        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var lower = term.ToLower();
        var active = _context.StockCards.AsNoTracking().Where(card => card.CompanyId == companyId && card.IsActive);

        // Önce birebir barkod / kod eşleşmesi (okuyucu); yoksa kod, ad, barkod içinde arama.
        var exactIds = await active
            .Where(card => card.Code == term || card.Barcode == term
                || _context.StockCardBarcodes.Any(barcode => barcode.StockCardId == card.Id && barcode.Barcode == term))
            .Select(card => card.Id)
            .ToListAsync(cancellationToken);
        var cards = exactIds.Count > 0
            ? await active.Where(card => exactIds.Contains(card.Id)).ToListAsync(cancellationToken)
            : await active
                .Where(card => card.Code.ToLower().Contains(lower) || card.Name.ToLower().Contains(lower)
                    || (card.Barcode != null && card.Barcode.Contains(term)))
                .OrderBy(card => card.Name)
                .Take(Limit)
                .ToListAsync(cancellationToken);

        var ids = cards.Select(card => card.Id).ToList();
        var available = request.WarehouseId is int warehouseId
            ? await _context.StockBalances.AsNoTracking()
                .Where(balance => balance.CompanyId == companyId && balance.WarehouseId == warehouseId && ids.Contains(balance.StockCardId))
                .Select(balance => new { balance.StockCardId, balance.Quantity })
                .ToDictionaryAsync(balance => balance.StockCardId, balance => balance.Quantity, cancellationToken)
            : [];

        return cards.Select(card =>
        {
            var isService = card.CardType == StockCardType.Service;
            return new StoreSaleItemDto
            {
                StockCardId = card.Id,
                Code = card.Code,
                Name = card.Name,
                Barcode = card.Barcode,
                UnitCode = card.UnitCode,
                IsService = isService,
                UnitPrice = card.StorePrice,
                VatRate = card.SalesVatRate,
                Available = isService || request.WarehouseId is null ? null : available.GetValueOrDefault(card.Id),
                ExactMatch = exactIds.Count == 1
            };
        }).ToList();
    }
}

public class GetStoreSaleFormQueryHandler : IRequestHandler<GetStoreSaleFormQuery, StoreSaleFormDto>
{
    private readonly IApplicationDbContext _context;

    public GetStoreSaleFormQueryHandler(IApplicationDbContext context) => _context = context;

    public async Task<StoreSaleFormDto> Handle(GetStoreSaleFormQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var warehouses = await _context.Warehouses.AsNoTracking()
            .Where(w => w.CompanyId == companyId).OrderBy(w => w.Id)
            .Select(w => new StoreSaleOption(w.Id, w.Code, w.Name)).ToListAsync(cancellationToken);
        var cash = await _context.CashAccounts.AsNoTracking()
            .Where(c => c.CompanyId == companyId && c.IsActive && c.AccountType == CashAccountType.Cash).OrderBy(c => c.Code)
            .Select(c => new StoreSaleOption(c.Id, c.Code, c.Name)).ToListAsync(cancellationToken);
        var banks = await _context.BankAccounts.AsNoTracking()
            .Where(b => b.CompanyId == companyId && b.IsActive).OrderBy(b => b.Code)
            .Select(b => new StoreSaleOption(b.Id, b.Code, b.Name)).ToListAsync(cancellationToken);
        var customers = await _context.Customers.AsNoTracking()
            .Where(c => c.CompanyId == companyId && c.IsActive && !c.IsRetailDefault).OrderBy(c => c.Name)
            .Select(c => new StoreSaleOption(c.Id, c.Code, c.Name)).ToListAsync(cancellationToken);

        return new StoreSaleFormDto
        {
            Warehouses = warehouses,
            CashAccounts = cash,
            BankAccounts = banks,
            Customers = customers,
            DefaultWarehouseId = warehouses.FirstOrDefault()?.Id,
            DefaultCashAccountId = cash.FirstOrDefault()?.Id,
            DefaultBankAccountId = banks.FirstOrDefault()?.Id
        };
    }
}
