using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Entities;

namespace Tasko.Application.Sales.Storefront;

public static class B2CStockPublication
{
    /// <summary>
    /// When UnpublishWhenOutOfStock is on, marks published listings unpublished if sellable qty &lt;= 0.
    /// Mutates tracked entities; does not call SaveChanges.
    /// </summary>
    public static async Task SyncAfterStockChangeAsync(
        IApplicationDbContext context,
        int companyId,
        IReadOnlyCollection<int> stockCardIds,
        CancellationToken cancellationToken)
    {
        if (stockCardIds.Count == 0)
        {
            return;
        }

        var config = await context.B2CIntegrationConfigs
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.CompanyId == companyId, cancellationToken);
        if (config is not { UnpublishWhenOutOfStock: true })
        {
            return;
        }

        var ids = stockCardIds.Distinct().ToList();
        var listings = await context.B2CProductListings
            .Where(listing => ids.Contains(listing.ProductId) && listing.IsPublished)
            .ToListAsync(cancellationToken);
        if (listings.Count == 0)
        {
            return;
        }

        var warehouseId = await context.Warehouses
            .Where(warehouse => warehouse.CompanyId == companyId)
            .OrderBy(warehouse => warehouse.Code)
            .Select(warehouse => (int?)warehouse.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (warehouseId is null)
        {
            return;
        }

        var cards = await context.StockCards
            .Where(card => ids.Contains(card.Id))
            .ToListAsync(cancellationToken);
        var bundleIds = cards.Where(card => card.IsBundle).Select(card => card.Id).ToList();
        var recipe = bundleIds.Count == 0
            ? []
            : await context.ProductBundleItems
                .Where(item => bundleIds.Contains(item.BundleStockCardId))
                .ToListAsync(cancellationToken);
        var balanceIds = ids.Concat(recipe.Select(item => item.ComponentStockCardId)).Distinct().ToList();
        var balances = await context.StockBalances
            .Where(balance => balance.WarehouseId == warehouseId && balanceIds.Contains(balance.StockCardId))
            .ToListAsync(cancellationToken);

        var buffer = config.SafetyStockBuffer;
        var unpublishedIds = new List<int>();
        foreach (var listing in listings)
        {
            var card = cards.FirstOrDefault(item => item.Id == listing.ProductId);
            if (card is null)
            {
                continue;
            }

            var sellable = StorefrontCatalog.Quantity(card, warehouseId, balances, recipe, buffer);
            if (sellable > 0)
            {
                continue;
            }

            listing.IsPublished = false;
            listing.IsFeatured = false;
            listing.SyncSource = B2CIsolatedStore.SourceSyncJob;
            listing.LastSyncedAt = DateTimeOffset.UtcNow;
            card.IsPublishedOnB2C = false;
            card.IsFeaturedOnB2C = false;
            unpublishedIds.Add(card.Id);
        }

        if (unpublishedIds.Count > 0)
        {
            context.B2CIntegrationLogs.Add(new B2CIntegrationLog
            {
                CompanyId = companyId,
                Source = B2CIsolatedStore.SourceSyncJob,
                Operation = "UnpublishWhenOutOfStock",
                AffectedRecords = unpublishedIds.Count,
                IsSuccess = true,
                Detail = $"CardIds={string.Join(',', unpublishedIds)}",
                CreatedAt = DateTimeOffset.UtcNow
            });
        }
    }
}
