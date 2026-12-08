using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.Storefront;

internal static class StorefrontCatalog
{
    public static decimal SalePrice(IEnumerable<ProductChannelPrice> prices, int stockCardId)
    {
        return Quote(prices, stockCardId).SalePrice;
    }

    public static decimal? CompareAtPrice(IEnumerable<ProductChannelPrice> prices, int stockCardId)
    {
        return Quote(prices, stockCardId).CompareAtPrice;
    }

    private static (decimal SalePrice, decimal? CompareAtPrice) Quote(IEnumerable<ProductChannelPrice> prices, int stockCardId)
    {
        var rows = prices.Where(price => price.StockCardId == stockCardId && price.IsActive);
        var b2c = rows.FirstOrDefault(price => price.Channel == SalesChannel.B2C && price.SalePrice > 0);
        var store = rows.FirstOrDefault(price => price.Channel == SalesChannel.Store && price.SalePrice > 0);
        var sale = (b2c ?? store)?.SalePrice ?? 0m;
        decimal? compare = b2c is not null && store is not null && b2c.SalePrice < store.SalePrice
            ? store.SalePrice
            : null;
        return (sale, compare);
    }

    public static bool IsUncategorized(StockCategory category)
    {
        return string.Equals(category.Code, "000", StringComparison.Ordinal)
            || string.Equals(category.Name, "Kategorisiz Kartlar", StringComparison.OrdinalIgnoreCase);
    }

    public static decimal Quantity(
        StockCard card,
        int? warehouseId,
        IReadOnlyList<StockBalance> balances,
        IReadOnlyList<ProductBundleItem> recipe,
        int safetyStockBuffer = 0)
    {
        var onHand = OnHand(card, warehouseId, balances, recipe);
        var sellable = onHand - safetyStockBuffer;
        return sellable < 0 ? 0m : sellable;
    }

    private static decimal OnHand(
        StockCard card,
        int? warehouseId,
        IReadOnlyList<StockBalance> balances,
        IReadOnlyList<ProductBundleItem> recipe)
    {
        if (warehouseId is null)
        {
            return 0m;
        }

        if (!card.IsBundle)
        {
            return balances
                .Where(balance => balance.StockCardId == card.Id && balance.WarehouseId == warehouseId)
                .Sum(balance => balance.Quantity);
        }

        var items = recipe.Where(item => item.BundleStockCardId == card.Id).ToList();
        if (items.Count == 0)
        {
            return 0m;
        }

        decimal? sets = null;
        foreach (var item in items)
        {
            var onHand = balances
                .Where(balance => balance.StockCardId == item.ComponentStockCardId && balance.WarehouseId == warehouseId)
                .Sum(balance => balance.Quantity);
            var possible = item.Quantity == 0 ? 0m : onHand / item.Quantity;
            sets = sets is null ? possible : Math.Min(sets.Value, possible);
        }

        return sets ?? 0m;
    }
}
