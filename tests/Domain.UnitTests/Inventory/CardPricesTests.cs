using Tasko.Domain.Entities;
using Tasko.Domain.Inventory;
using NUnit.Framework;
using Shouldly;

namespace Tasko.Domain.UnitTests.Inventory;

public class CardPricesTests
{
    [Test]
    public void ChannelPricesFallBackToStorePriceWhenZero()
    {
        var card = new StockCard { StorePrice = 100m };

        CardPrices.Web(card).ShouldBe(100m);
        CardPrices.Dealer(card).ShouldBe(100m);
        CardPrices.Marketplace(null, card).ShouldBe(100m);
        CardPrices.Marketplace(0m, card).ShouldBe(100m);
    }

    [Test]
    public void ChannelPricesWinWhenSet()
    {
        var card = new StockCard { StorePrice = 100m, WebPrice = 95m, DealerPrice = 70m };

        CardPrices.Web(card).ShouldBe(95m);
        CardPrices.Dealer(card).ShouldBe(70m);
        CardPrices.Marketplace(120m, card).ShouldBe(120m);
    }
}
