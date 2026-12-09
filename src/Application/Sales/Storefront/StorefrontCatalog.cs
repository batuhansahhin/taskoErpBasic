using Tasko.Domain.Entities;

namespace Tasko.Application.Sales.Storefront;

internal static class StorefrontCatalog
{
    /// <summary>Vitrin fiyatı: kartın web fiyatı; 0 ise mağaza fiyatı.</summary>
    public static decimal SalePrice(StockCard card)
    {
        return card.WebPrice > 0 ? card.WebPrice : card.StorePrice;
    }

    /// <summary>Web fiyatı mağaza fiyatından düşükse mağaza fiyatı üstü çizili gösterilir.</summary>
    public static decimal? CompareAtPrice(StockCard card)
    {
        return card.WebPrice > 0 && card.StorePrice > card.WebPrice ? card.StorePrice : null;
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
