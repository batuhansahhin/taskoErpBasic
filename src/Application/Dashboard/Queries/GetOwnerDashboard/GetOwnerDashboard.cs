using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;

namespace Tasko.Application.Dashboard.Queries.GetOwnerDashboard;

[Authorize(Roles = RoleSets.Dashboard)]
public record GetOwnerDashboardQuery : IRequest<OwnerDashboardDto>;

public class OwnerDashboardDto
{
    public decimal MarketplaceRevenue { get; init; }

    public decimal B2CRevenue { get; init; }

    public decimal ChannelDeductions { get; init; }

    public decimal RealNetProfit { get; init; }

    public decimal TotalCredit { get; init; }

    public IReadOnlyList<CriticalStockDto> CriticalStocks { get; init; } = [];

    public IReadOnlyList<DeadStockDto> DeadStocks { get; init; } = [];

    public IReadOnlyList<CreditCustomerDto> TopCreditCustomers { get; init; } = [];
}

public class CriticalStockDto
{
    public int StockCardId { get; init; }

    public string Name { get; init; } = string.Empty;

    public string? Barcode { get; init; }

    public decimal Quantity { get; init; }

    public decimal UnitCost { get; init; }
}

public class DeadStockDto
{
    public int StockCardId { get; init; }

    public string Name { get; init; } = string.Empty;

    public string? Barcode { get; init; }

    public decimal Quantity { get; init; }

    public decimal ShelfCost { get; init; }
}

public class CreditCustomerDto
{
    public int CustomerId { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string? Phone { get; init; }

    public decimal Balance { get; init; }
}

public class GetOwnerDashboardQueryHandler : IRequestHandler<GetOwnerDashboardQuery, OwnerDashboardDto>
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;

    public GetOwnerDashboardQueryHandler(IApplicationDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<OwnerDashboardDto> Handle(GetOwnerDashboardQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        var since = today.AddDays(-30);

        var sales =
            from line in _context.StockDocumentLines.AsNoTracking()
            join document in _context.StockDocuments.AsNoTracking() on line.StockDocumentId equals document.Id
            where document.CompanyId == companyId
                && document.Status == DocumentStatus.Posted
                && document.DocumentDate == today
                && document.DocumentType == StockDocumentType.MarketplaceSale
                && !_context.MarketplaceOrders.Any(order => order.StockDocumentId == document.Id && order.Status == MarketplaceOrderStatus.Cancelled)
            select new
            {
                document.Id,
                document.DocumentType,
                line.Quantity,
                line.UnitPrice,
                line.ChannelDeductionSnapshot,
                line.NetProfitSnapshot
            };

        var saleRows = await sales.ToListAsync(cancellationToken);
        var b2cDocumentIds = await _context.MarketplaceOrders.AsNoTracking()
            .Where(order => order.CompanyId == companyId && order.Channel == SalesChannel.B2C && order.StockDocumentId != null)
            .Select(order => order.StockDocumentId!.Value)
            .ToListAsync(cancellationToken);
        var b2cRevenue = saleRows
            .Where(row => row.DocumentType == StockDocumentType.MarketplaceSale && b2cDocumentIds.Contains(row.Id))
            .Sum(row => row.Quantity * row.UnitPrice);
        var marketplaceRevenue = saleRows
            .Where(row => row.DocumentType == StockDocumentType.MarketplaceSale && !b2cDocumentIds.Contains(row.Id))
            .Sum(row => row.Quantity * row.UnitPrice);
        var channelDeductions = saleRows.Sum(row => row.ChannelDeductionSnapshot);
        var netProfit = saleRows.Sum(row => row.NetProfitSnapshot);

        var wasteCost = await (
            from line in _context.StockDocumentLines.AsNoTracking()
            join document in _context.StockDocuments.AsNoTracking() on line.StockDocumentId equals document.Id
            where document.CompanyId == companyId
                && document.Status == DocumentStatus.Posted
                && document.DocumentDate == today
                && document.DocumentType == StockDocumentType.WasteOut
            select (decimal?)(line.Quantity * line.UnitCost))
            .SumAsync(cancellationToken) ?? 0m;

        var balances = await (
            from balance in _context.StockBalances.AsNoTracking()
            join card in _context.StockCards.AsNoTracking() on balance.StockCardId equals card.Id
            where balance.CompanyId == companyId && !card.IsBundle
            select new BalanceRow(card.Id, card.Name, card.Barcode, balance.Quantity, balance.AverageUnitCost))
            .ToListAsync(cancellationToken);

        var soldCardIds = await (
            from line in _context.StockDocumentLines.AsNoTracking()
            join document in _context.StockDocuments.AsNoTracking() on line.StockDocumentId equals document.Id
            where document.CompanyId == companyId
                && document.Status == DocumentStatus.Posted
                && document.DocumentDate >= since
                && document.DocumentDate <= today
                && ((document.DocumentType == StockDocumentType.MarketplaceSale
                        && !_context.MarketplaceOrders.Any(order => order.StockDocumentId == document.Id && order.Status == MarketplaceOrderStatus.Cancelled))
                    || document.DocumentType == StockDocumentType.B2BSale)
            select line.StockCardId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var grouped = balances
            .GroupBy(row => row.StockCardId)
            .Select(group =>
            {
                var quantity = group.Sum(row => row.Quantity);
                var shelf = group.Sum(row => row.Quantity * row.UnitCost);
                var unitCost = quantity == 0 ? group.Max(row => row.UnitCost) : shelf / quantity;
                var first = group.First();
                return new GroupedStock(first.StockCardId, first.Name, first.Barcode, quantity, Round(unitCost), Round(shelf));
            })
            .ToList();

        var critical = grouped
            .Where(row => row.Quantity < 3)
            .OrderBy(row => row.Quantity)
            .ThenBy(row => row.Name)
            .Select(row => new CriticalStockDto
            {
                StockCardId = row.StockCardId,
                Name = row.Name,
                Barcode = row.Barcode,
                Quantity = row.Quantity,
                UnitCost = row.UnitCost
            })
            .ToList();

        var dead = grouped
            .Where(row => row.Quantity > 0 && !soldCardIds.Contains(row.StockCardId))
            .OrderByDescending(row => row.ShelfCost)
            .ThenBy(row => row.Name)
            .Select(row => new DeadStockDto
            {
                StockCardId = row.StockCardId,
                Name = row.Name,
                Barcode = row.Barcode,
                Quantity = row.Quantity,
                ShelfCost = row.ShelfCost
            })
            .ToList();

        var creditNets = await _context.CustomerLedgerEntries
            .AsNoTracking()
            .Where(entry => entry.CompanyId == companyId)
            .GroupBy(entry => entry.CustomerId)
            .Select(group => new { CustomerId = group.Key, Balance = group.Sum(entry => entry.Amount) })
            .ToListAsync(cancellationToken);

        var positiveCredit = creditNets
            .Where(row => row.Balance > 0)
            .OrderByDescending(row => row.Balance)
            .ToList();
        var topIds = positiveCredit.Take(5).Select(row => row.CustomerId).ToList();
        var customers = await _context.Customers
            .AsNoTracking()
            .Where(customer => topIds.Contains(customer.Id))
            .ToListAsync(cancellationToken);
        var creditRows = positiveCredit
            .Take(5)
            .Select(row =>
            {
                var customer = customers.Single(item => item.Id == row.CustomerId);
                return new CreditCustomerDto
                {
                    CustomerId = customer.Id,
                    Code = customer.Code,
                    Name = customer.Name,
                    Phone = customer.FirstContact(PartyContactType.Mobile, PartyContactType.Phone),
                    Balance = row.Balance
                };
            })
            .ToList();
        var totalCredit = positiveCredit.Sum(row => row.Balance);

        return new OwnerDashboardDto
        {
            MarketplaceRevenue = Round(marketplaceRevenue),
            B2CRevenue = Round(b2cRevenue),
            ChannelDeductions = Round(channelDeductions),
            RealNetProfit = Round(netProfit - wasteCost),
            TotalCredit = Round(totalCredit),
            CriticalStocks = critical,
            DeadStocks = dead,
            TopCreditCustomers = creditRows
        };
    }

    private static decimal Round(decimal value) => decimal.Round(value, 4, MidpointRounding.AwayFromZero);

    private sealed record BalanceRow(int StockCardId, string Name, string? Barcode, decimal Quantity, decimal UnitCost);

    private sealed record GroupedStock(int StockCardId, string Name, string? Barcode, decimal Quantity, decimal UnitCost, decimal ShelfCost);
}
