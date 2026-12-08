using Tasko.Domain.Entities;
using Tasko.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace Tasko.Domain.UnitTests.Inventory;

public class StockBalanceTests
{
    [Test]
    public void ReceiptUpdatesQuantityMovingAverageAndRowVersion()
    {
        var balance = StockBalance.Open(companyId: 1, warehouseId: 7, stockCardId: 10);

        balance.Apply(5m, 10m);
        balance.Apply(5m, 20m);

        balance.Quantity.ShouldBe(10m);
        balance.AverageUnitCost.ShouldBe(15m);
        balance.RowVersion.ShouldBe(2);
    }

    [Test]
    public void IssueAboveBalanceIsRejectedAndLeavesTheRowUntouched()
    {
        var balance = StockBalance.Open(1, 7, 10);
        balance.Apply(5m, 10m);

        Should.Throw<DocumentPostingException>(() => balance.Apply(-6m, 10m));

        balance.Quantity.ShouldBe(5m);
        balance.AverageUnitCost.ShouldBe(10m);
        balance.RowVersion.ShouldBe(1);
    }
}
