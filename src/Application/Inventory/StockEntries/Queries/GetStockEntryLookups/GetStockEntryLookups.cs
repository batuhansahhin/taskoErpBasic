using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Models;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;

namespace Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;

[Authorize(Roles = RoleSets.StockMovements)]
public record GetStockEntryLookupsQuery : IRequest<StockEntryLookupsDto>;

public class StockEntryCardLookupDto
{
    public int Id { get; init; }

    public string Title { get; init; } = string.Empty;

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string Barcode { get; init; } = string.Empty;

    public IReadOnlyList<string> Barcodes { get; init; } = [];

    public decimal LastUnitCost { get; init; }

    /// <summary>Kartın alış fiyatı; manuel girişte varsayılan birim maliyet.</summary>
    public decimal PurchasePrice { get; init; }

    public IReadOnlyList<StockEntryBalanceDto> Balances { get; init; } = [];
}

public class StockEntryBalanceDto
{
    public int WarehouseId { get; init; }

    public decimal Quantity { get; init; }
}

public class StockEntryLookupsDto
{
    public IReadOnlyList<LookupDto> Warehouses { get; init; } = [];

    public IReadOnlyList<StockEntryCardLookupDto> StockCards { get; init; } = [];

    public IReadOnlyList<LookupDto> Suppliers { get; init; } = [];
}

public class GetStockEntryLookupsQueryHandler : IRequestHandler<GetStockEntryLookupsQuery, StockEntryLookupsDto>
{
    private readonly IApplicationDbContext _context;

    public GetStockEntryLookupsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<StockEntryLookupsDto> Handle(GetStockEntryLookupsQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);

        var warehouses = await _context.Warehouses
            .AsNoTracking()
            .Where(w => w.CompanyId == companyId)
            .OrderBy(w => w.Code)
            .Select(w => new LookupDto { Id = w.Id, Title = w.Code + " — " + w.Name })
            .ToListAsync(cancellationToken);

        var stockCards = await _context.StockCards
            .AsNoTracking()
            .Where(c => c.CompanyId == companyId && c.IsActive && c.CardType != StockCardType.Service)
            .OrderBy(c => c.Code)
            .Select(c => new StockEntryCardLookupDto
            {
                Id = c.Id,
                Code = c.Code,
                Name = c.Name,
                Barcode = c.Barcode ?? string.Empty,
                Title = c.Code + " — " + c.Name,
                PurchasePrice = c.PurchasePrice
            })
            .ToListAsync(cancellationToken);

        var extras = await _context.StockCardBarcodes
            .AsNoTracking()
            .Where(barcode => barcode.CompanyId == companyId)
            .Select(barcode => new { barcode.StockCardId, barcode.Barcode })
            .ToListAsync(cancellationToken);
        var extraLookup = extras
            .GroupBy(item => item.StockCardId)
            .ToDictionary(group => group.Key, group => group.Select(item => item.Barcode).ToList());

        var balances = await _context.StockBalances
            .AsNoTracking()
            .Where(balance => balance.CompanyId == companyId)
            .Select(balance => new { balance.StockCardId, balance.WarehouseId, balance.Quantity })
            .ToListAsync(cancellationToken);
        var balanceLookup = balances
            .GroupBy(item => item.StockCardId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<StockEntryBalanceDto>)group
                    .Select(item => new StockEntryBalanceDto { WarehouseId = item.WarehouseId, Quantity = item.Quantity })
                    .ToList());

        var costRows = await _context.StockDocumentLines
            .AsNoTracking()
            .Where(line => line.StockDocument.CompanyId == companyId
                && line.StockDocument.Status == DocumentStatus.Posted
                && (line.StockDocument.DocumentType == StockDocumentType.ManualEntry
                    || line.StockDocument.DocumentType == StockDocumentType.OpeningEntry))
            .OrderByDescending(line => line.StockDocument.DocumentDate)
            .ThenByDescending(line => line.Id)
            .Select(line => new { line.StockCardId, line.UnitCost })
            .ToListAsync(cancellationToken);
        var lastCosts = new Dictionary<int, decimal>();
        foreach (var row in costRows)
        {
            lastCosts.TryAdd(row.StockCardId, row.UnitCost);
        }

        stockCards = stockCards
            .Select(card =>
            {
                var barcodes = new List<string>();
                if (!string.IsNullOrWhiteSpace(card.Barcode)) barcodes.Add(card.Barcode);
                if (extraLookup.TryGetValue(card.Id, out var extraBarcodes)) barcodes.AddRange(extraBarcodes);
                return new StockEntryCardLookupDto
                {
                    Id = card.Id,
                    Code = card.Code,
                    Name = card.Name,
                    Barcode = card.Barcode,
                    Title = card.Title,
                    Barcodes = barcodes,
                    LastUnitCost = lastCosts.GetValueOrDefault(card.Id),
                    PurchasePrice = card.PurchasePrice,
                    Balances = balanceLookup.GetValueOrDefault(card.Id) ?? []
                };
            })
            .ToList();

        var suppliers = await _context.Suppliers
            .AsNoTracking()
            .Where(supplier => supplier.CompanyId == companyId && supplier.IsActive)
            .OrderBy(supplier => supplier.Code)
            .Select(supplier => new LookupDto { Id = supplier.Id, Title = supplier.Code + " — " + supplier.Name })
            .ToListAsync(cancellationToken);

        return new StockEntryLookupsDto
        {
            Warehouses = warehouses,
            StockCards = stockCards,
            Suppliers = suppliers
        };
    }
}
