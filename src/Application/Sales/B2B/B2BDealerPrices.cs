using Tasko.Domain.Entities;
using Tasko.Domain.Inventory;

namespace Tasko.Application.Sales.B2B;

/// <summary>
/// Bayi birim fiyatı stok kartındadır: bayi fiyatı; 0 ise mağaza satış fiyatı. Katalog ve sipariş aynı fiyatı kullanır.
/// </summary>
internal static class B2BDealerPrices
{
    public static IReadOnlyDictionary<int, decimal> Load(IReadOnlyList<StockCard> cards)
    {
        return cards.ToDictionary(card => card.Id, CardPrices.Dealer);
    }
}
