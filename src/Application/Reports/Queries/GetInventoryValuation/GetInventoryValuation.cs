using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Reports.Queries.GetInventoryValuation;

[Authorize(Roles = RoleSets.StockReports)]
public record GetInventoryValuationQuery : IRequest<InventoryValuationDto>;

public class InventoryValuationDto
{
    public IReadOnlyList<InventoryValuationRowDto> Items { get; init; } = [];

    public decimal TotalValue { get; init; }
}

public class InventoryValuationRowDto
{
    public int StockCardId { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string? Barcode { get; init; }

    public decimal OnHand { get; init; }

    public decimal UnitCost { get; init; }

    public decimal InventoryValue { get; init; }
}

public class GetInventoryValuationQueryHandler : IRequestHandler<GetInventoryValuationQuery, InventoryValuationDto>
{
    private readonly IApplicationDbContext _context;

    public GetInventoryValuationQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<InventoryValuationDto> Handle(GetInventoryValuationQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var cards = await _context.StockCards.AsNoTracking()
            .Where(card => card.CompanyId == companyId)
            .OrderBy(card => card.Code)
            .Select(card => new { card.Id, card.Code, card.Name, card.Barcode })
            .ToListAsync(cancellationToken);
        var balances = await _context.StockBalances.AsNoTracking()
            .Where(balance => balance.CompanyId == companyId)
            .Select(balance => new { balance.StockCardId, balance.Quantity, balance.AverageUnitCost })
            .ToListAsync(cancellationToken);

        var items = cards.Select(card =>
        {
            var rows = balances.Where(balance => balance.StockCardId == card.Id).ToList();
            var onHand = rows.Sum(row => row.Quantity);
            var unitCost = onHand > 0
                ? rows.Sum(row => row.Quantity * row.AverageUnitCost) / onHand
                : rows.FirstOrDefault()?.AverageUnitCost ?? 0m;
            var value = onHand > 0 ? decimal.Round(onHand * unitCost, 4, MidpointRounding.AwayFromZero) : 0m;
            return new InventoryValuationRowDto
            {
                StockCardId = card.Id,
                Code = card.Code,
                Name = card.Name,
                Barcode = card.Barcode,
                OnHand = onHand,
                UnitCost = decimal.Round(unitCost, 4, MidpointRounding.AwayFromZero),
                InventoryValue = value
            };
        }).ToList();

        return new InventoryValuationDto
        {
            Items = items,
            TotalValue = items.Sum(item => item.InventoryValue)
        };
    }
}
