using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.Marketplace;

/// <summary>
/// Sprint 8.2: stok her değiştiğinde (mağaza satışı, manuel giriş, devir, sayım, pazaryeri satış/iade) pazaryerine
/// eşlenmiş kartların yeni miktarı senkron kuyruğuna düşer. Tek çağrı yeri <see cref="Inventory.StockPostingService"/>.
/// Eşlenmemiş kart kuyruğa girmez; set bileşeni değişirse seti eşlenmiş olan kart da kuyruğa girer.
/// SaveChanges çağırmaz.
/// </summary>
internal static class MarketplaceStockPublication
{
    public static async Task QueueAfterStockChangeAsync(
        IApplicationDbContext context,
        IMarketplaceStockQueue queue,
        int companyId,
        IReadOnlyCollection<StockBalance> balances,
        CancellationToken cancellationToken)
    {
        if (balances.Count == 0)
        {
            return;
        }

        var changed = balances.Select(balance => balance.StockCardId).Distinct().ToList();
        var bundleIds = await context.ProductBundleItems.AsNoTracking()
            .Where(item => item.CompanyId == companyId && changed.Contains(item.ComponentStockCardId))
            .Select(item => item.BundleStockCardId)
            .Distinct()
            .ToListAsync(cancellationToken);
        var mappings = await context.MarketplaceProductMappings
            .Where(item => item.CompanyId == companyId && (changed.Contains(item.StockCardId) || bundleIds.Contains(item.StockCardId)))
            .ToListAsync(cancellationToken);
        if (mappings.Count == 0)
        {
            return;
        }

        var mappedCards = mappings.Select(item => item.StockCardId).ToHashSet();
        var componentsOfMappedBundles = bundleIds.Any(mappedCards.Contains)
            ? await context.ProductBundleItems.AsNoTracking()
                .Where(item => item.CompanyId == companyId && mappedCards.Contains(item.BundleStockCardId))
                .Select(item => item.ComponentStockCardId)
                .ToListAsync(cancellationToken)
            : [];

        foreach (var balance in balances.GroupBy(item => item.StockCardId).Select(group => group.Last()))
        {
            if (mappedCards.Contains(balance.StockCardId) || componentsOfMappedBundles.Contains(balance.StockCardId))
            {
                queue.QueueStock(companyId, balance.WarehouseId, balance.StockCardId, balance.Quantity);
            }
        }

        foreach (var mapping in mappings)
        {
            mapping.SyncStatus = MarketplaceSyncStatus.Queued;
        }
    }
}
