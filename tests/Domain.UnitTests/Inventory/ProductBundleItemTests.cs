using Tasko.Domain.Entities;
using NUnit.Framework;
using Shouldly;

namespace Tasko.Domain.UnitTests.Inventory;

public class ProductBundleItemTests
{
    [Test]
    public void RecipeKeepsTheComponentQuantity()
    {
        var item = ProductBundleItem.Create(companyId: 1, bundleStockCardId: 4, componentStockCardId: 9, quantity: 2m);

        item.BundleStockCardId.ShouldBe(4);
        item.ComponentStockCardId.ShouldBe(9);
        item.Quantity.ShouldBe(2m);
    }

    [Test]
    public void BundleCannotContainItself()
    {
        Should.Throw<ArgumentException>(() => ProductBundleItem.Create(1, 4, 4, 1m));
    }

    [Test]
    public void ComponentQuantityMustBePositive()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => ProductBundleItem.Create(1, 4, 9, 0m));
    }
}
