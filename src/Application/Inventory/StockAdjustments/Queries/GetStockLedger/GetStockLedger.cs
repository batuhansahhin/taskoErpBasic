using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;

namespace Tasko.Application.Inventory.StockAdjustments.Queries.GetStockLedger;

[Authorize(Roles = RoleSets.StockReports)]
public record GetStockLedgerQuery : IRequest<StockLedgerPageDto>
{
    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    public StockDocumentType? DocumentType { get; init; }

    public SalesChannel? Channel { get; init; }

    public int? WarehouseId { get; init; }

    public string? Search { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 50;
}

public class StockLedgerPageDto
{
    public IReadOnlyList<StockLedgerItemDto> Items { get; init; } = [];

    public int Page { get; init; }

    public int PageSize { get; init; }

    public int TotalCount { get; init; }
}

public class StockLedgerItemDto
{
    public int LineId { get; init; }

    public int DocumentId { get; init; }

    public string DocumentNo { get; init; } = string.Empty;

    public DateOnly DocumentDate { get; init; }

    public StockDocumentType DocumentType { get; init; }

    public SalesChannel? Channel { get; init; }

    public int WarehouseId { get; init; }

    public string WarehouseName { get; init; } = string.Empty;

    public int StockCardId { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string? Barcode { get; init; }

    public decimal Quantity { get; init; }

    public int Direction { get; init; }

    public decimal SignedQuantity { get; init; }

    public decimal UnitCost { get; init; }

    public decimal UnitPrice { get; init; }

    public decimal ChannelDeduction { get; init; }

    public decimal NetProfit { get; init; }
}

public class GetStockLedgerQueryHandler : IRequestHandler<GetStockLedgerQuery, StockLedgerPageDto>
{
    private readonly IApplicationDbContext _context;

    public GetStockLedgerQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<StockLedgerPageDto> Handle(GetStockLedgerQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var page = request.Page < 1 ? 1 : request.Page;
        var pageSize = request.PageSize is < 1 or > 100 ? 50 : request.PageSize;

        var query =
            from line in _context.StockDocumentLines.AsNoTracking()
            join document in _context.StockDocuments.AsNoTracking() on line.StockDocumentId equals document.Id
            join card in _context.StockCards.AsNoTracking() on line.StockCardId equals card.Id
            join warehouse in _context.Warehouses.AsNoTracking() on document.WarehouseId equals warehouse.Id
            join ledger in _context.StockLedgerEntries.AsNoTracking() on line.Id equals ledger.StockDocumentLineId into ledgers
            from ledger in ledgers.DefaultIfEmpty()
            where document.CompanyId == companyId && document.Status == DocumentStatus.Posted
            select new { line, document, card, warehouse, ledger };

        if (request.From is DateOnly from)
        {
            query = query.Where(item => item.document.DocumentDate >= from);
        }

        if (request.To is DateOnly to)
        {
            query = query.Where(item => item.document.DocumentDate <= to);
        }

        if (request.DocumentType is StockDocumentType documentType)
        {
            query = query.Where(item => item.document.DocumentType == documentType);
        }

        if (request.Channel is SalesChannel channel)
        {
            query = channel == SalesChannel.B2B
                ? query.Where(item => item.document.DocumentType == StockDocumentType.B2BSale)
                : query.Where(item => item.document.DocumentType == StockDocumentType.MarketplaceSale);
        }

        if (request.WarehouseId is > 0)
        {
            query = query.Where(item => item.document.WarehouseId == request.WarehouseId);
        }

        var search = request.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
        {
            var term = search.ToLower();
            query = query.Where(item =>
                item.card.Name.ToLower().Contains(term)
                || item.card.Code.ToLower().Contains(term)
                || (item.card.Barcode != null && item.card.Barcode.ToLower().Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(item => item.document.DocumentDate)
            .ThenByDescending(item => item.line.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(item => new StockLedgerItemDto
            {
                LineId = item.line.Id,
                DocumentId = item.document.Id,
                DocumentNo = item.document.DocumentNo,
                DocumentDate = item.document.DocumentDate,
                DocumentType = item.document.DocumentType,
                Channel = item.document.DocumentType == StockDocumentType.B2BSale ? SalesChannel.B2B : null,
                WarehouseId = item.warehouse.Id,
                WarehouseName = item.warehouse.Name,
                StockCardId = item.card.Id,
                Code = item.card.Code,
                Name = item.card.Name,
                Barcode = item.card.Barcode,
                Quantity = item.line.Quantity,
                SignedQuantity = item.ledger != null ? item.ledger.Quantity : 0m,
                Direction = item.ledger == null ? 0 : item.ledger.Quantity > 0 ? 1 : -1,
                UnitCost = item.line.UnitCost,
                UnitPrice = item.line.UnitPrice,
                ChannelDeduction = item.line.ChannelDeductionSnapshot,
                NetProfit = item.line.NetProfitSnapshot
            })
            .ToListAsync(cancellationToken);

        return new StockLedgerPageDto
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = total
        };
    }
}
