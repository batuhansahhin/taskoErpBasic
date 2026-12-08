using Tasko.Domain.Inventory;
using NUnit.Framework;
using Shouldly;

namespace Tasko.Domain.UnitTests.Inventory;

public class StockCardCodeTests
{
    [Test]
    public void CategoryCodeReceivesAFourDigitSequence()
    {
        StockCardCodes.Format("KUP", 1).ShouldBe("KUP-0001");
        StockCardCodes.Format("150.01", 2).ShouldBe("150.01-0002");
    }

    [Test]
    public void SequenceStartsAtOne()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => StockCardCodes.Format("150", 0));
    }
}
