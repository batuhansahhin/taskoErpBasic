using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.B2B;

/// <summary>
/// Bayi birim fiyatı: bayinin cari kartındaki geçerli satış fiyat listesi (iskonto düşülmüş),
/// listede ürün yoksa stok kartının toptan fiyatı. Katalog ve sipariş aynı fiyatı kullanır.
/// </summary>
internal static class B2BDealerPrices
{
    public static async Task<IReadOnlyDictionary<int, decimal>> LoadAsync(
        IApplicationDbContext context,
        Customer dealer,
        DateOnly today,
        IReadOnlyList<StockCard> cards,
        CancellationToken cancellationToken)
    {
        var prices = cards.ToDictionary(card => card.Id, card => card.B2BWholesalePrice);
        if (dealer.SalesPriceListId is not int priceListId || cards.Count == 0)
        {
            return prices;
        }

        var cardIds = cards.Select(card => card.Id).ToList();
        var items = await context.PriceListItems.AsNoTracking()
            .Where(item => item.PriceListId == priceListId
                && item.PriceList.CompanyId == dealer.CompanyId
                && item.PriceList.IsActive
                && item.PriceList.Kind == PriceKind.Sales
                && (item.PriceList.ValidFrom == null || item.PriceList.ValidFrom <= today)
                && (item.PriceList.ValidTo == null || item.PriceList.ValidTo >= today)
                && cardIds.Contains(item.StockCardId))
            .Select(item => new { item.StockCardId, item.UnitPrice, item.DiscountRate })
            .ToListAsync(cancellationToken);
        foreach (var item in items.Where(item => item.UnitPrice > 0))
        {
            prices[item.StockCardId] = decimal.Round(item.UnitPrice * (1 - item.DiscountRate / 100m), 2, MidpointRounding.AwayFromZero);
        }

        return prices;
    }
}
