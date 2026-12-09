using Tasko.Domain.Entities;

namespace Tasko.Domain.Inventory;

/// <summary>Kanal fiyatı kuralları: fiyat stok kartındadır; kanal fiyatı boşsa mağaza fiyatı kullanılır.</summary>
public static class CardPrices
{
    public static decimal Web(StockCard card) => Fallback(card.WebPrice, card);

    public static decimal Dealer(StockCard card) => Fallback(card.DealerPrice, card);

    /// <summary>Pazaryeri kanal fiyatı; boşsa kartın mağaza fiyatı.</summary>
    public static decimal Marketplace(decimal? channelPrice, StockCard card) => Fallback(channelPrice ?? 0m, card);

    private static decimal Fallback(decimal price, StockCard card) => price > 0 ? price : card.StorePrice;
}
