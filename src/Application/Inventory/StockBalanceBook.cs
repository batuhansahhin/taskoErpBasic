using Tasko.Application.Common.Interfaces;
using Tasko.Application.Sales.Storefront;
using Tasko.Domain.Entities;
using Tasko.Domain.Inventory;

namespace Tasko.Application.Inventory;

internal static class StockBalanceBook
{
    public static async Task<IReadOnlyList<StockBalance>> ApplyAsync(
        IApplicationDbContext context,
        StockDocument document,
        DocumentPosting posting,
        CancellationToken cancellationToken)
    {
        await CountLock.EnsureAsync(context, document, cancellationToken);
        var warehouseIds = posting.StockEntries.Select(entry => entry.WarehouseId).Distinct().ToList();
        var cardIds = posting.StockEntries.Select(entry => entry.StockCardId).Distinct().ToList();
        var balances = await context.StockBalances
            .Where(balance => balance.CompanyId == document.CompanyId
                && warehouseIds.Contains(balance.WarehouseId)
                && cardIds.Contains(balance.StockCardId))
            .ToListAsync(cancellationToken);

        foreach (var entry in posting.StockEntries)
        {
            var balance = balances.SingleOrDefault(item =>
                item.WarehouseId == entry.WarehouseId && item.StockCardId == entry.StockCardId);
            if (balance is null)
            {
                balance = StockBalance.Open(document.CompanyId, entry.WarehouseId, entry.StockCardId);
                balances.Add(balance);
                context.StockBalances.Add(balance);
            }

            balance.Apply(entry.Quantity, entry.UnitCost);
        }

        await B2CStockPublication.SyncAfterStockChangeAsync(context, document.CompanyId, cardIds, cancellationToken);
        return balances;
    }
}
