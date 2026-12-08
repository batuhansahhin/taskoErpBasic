using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Exceptions;
using Tasko.Domain.Inventory;
using NUnit.Framework;
using Shouldly;

namespace Tasko.Domain.UnitTests.Inventory;

public class ManualStockEntryPostingTests
{
    [Test]
    public void ManualEntryIncreasesStockAndDoesNotTouchCurrentAccount()
    {
        var effect = DocumentPostingRules.For(StockDocumentType.ManualEntry);

        effect.AffectsStock.ShouldBeTrue();
        effect.AffectsCurrentAccount.ShouldBeFalse();
        effect.StockSign.ShouldBe(1);

        var document = StockDocument.CreateDraft(
            companyId: 1,
            documentType: StockDocumentType.ManualEntry,
            documentNo: "MG-000001",
            documentDate: new DateOnly(2026, 11, 14),
            warehouseId: 7,
            description: "Açılış");

        document.AddLine(stockCardId: 10, quantity: 5m, unitCost: 12.5m);
        document.AddLine(stockCardId: 11, quantity: 3m, unitCost: 4m);

        var posting = document.Post(effect, new DateTimeOffset(2026, 11, 14, 9, 0, 0, TimeSpan.Zero));

        document.Status.ShouldBe(DocumentStatus.Posted);
        posting.StockEntries.Count.ShouldBe(2);
        posting.StockEntries.Sum(entry => entry.Quantity).ShouldBe(8m);
        posting.StockEntries.Single(entry => entry.StockCardId == 10).UnitCost.ShouldBe(12.5m);
        posting.StockEntries.Single(entry => entry.StockCardId == 11).UnitCost.ShouldBe(4m);
        posting.StockEntries.ShouldAllBe(entry => entry.WarehouseId == 7);
    }

    [Test]
    public void PostingTwiceIsRejected()
    {
        var document = PostedManualEntry();

        Should.Throw<DocumentPostingException>(() =>
            document.Post(DocumentPostingRules.For(StockDocumentType.ManualEntry), DateTimeOffset.UtcNow));
    }

    [Test]
    public void TransferPostsOutFromSourceAndInToTarget()
    {
        var effect = DocumentPostingRules.For(StockDocumentType.Transfer);
        effect.AffectsStock.ShouldBeTrue();
        effect.StockSign.ShouldBe(-1);

        var document = StockDocument.CreateDraft(
            companyId: 1,
            documentType: StockDocumentType.Transfer,
            documentNo: "TR-000001",
            documentDate: new DateOnly(2026, 11, 16),
            warehouseId: 1,
            description: "Depolar arası");
        document.TargetWarehouseId = 2;
        document.AddLine(stockCardId: 10, quantity: 4m, unitCost: 0m);

        var posting = document.PostTransfer(new DateTimeOffset(2026, 11, 16, 10, 0, 0, TimeSpan.Zero));

        document.Status.ShouldBe(DocumentStatus.Posted);
        posting.StockEntries.Count.ShouldBe(2);
        posting.StockEntries.ShouldContain(entry => entry.WarehouseId == 1 && entry.Quantity == -4m);
        posting.StockEntries.ShouldContain(entry => entry.WarehouseId == 2 && entry.Quantity == 4m);
    }

    [TestCase(StockDocumentType.OtherIn, 1, "DG")]
    [TestCase(StockDocumentType.ManualOut, -1, "MC")]
    [TestCase(StockDocumentType.InternalConsumption, -1, "SR")]
    [TestCase(StockDocumentType.OtherOut, -1, "DC")]
    public void ExtendedInOutDocumentTypesFollowSignAndPrefixRules(StockDocumentType type, int expectedSign, string expectedPrefix)
    {
        var effect = DocumentPostingRules.For(type);

        effect.AffectsStock.ShouldBeTrue();
        effect.AffectsCurrentAccount.ShouldBeFalse();
        effect.StockSign.ShouldBe(expectedSign);
        DocumentPostingRules.NumberPrefix(type).ShouldBe(expectedPrefix);

        var document = StockDocument.CreateDraft(
            companyId: 1,
            documentType: type,
            documentNo: $"{expectedPrefix}-000001",
            documentDate: new DateOnly(2026, 12, 8),
            warehouseId: 3,
            description: "Test hareketi");
        document.AddLine(stockCardId: 20, quantity: 4m, unitCost: 15m);

        var posting = document.Post(effect, new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero));

        document.Status.ShouldBe(DocumentStatus.Posted);
        posting.StockEntries.Single().Quantity.ShouldBe(expectedSign * 4m);
    }

    private static StockDocument PostedManualEntry()
    {
        var document = StockDocument.CreateDraft(
            1,
            StockDocumentType.ManualEntry,
            "MG-000002",
            new DateOnly(2026, 11, 14),
            1,
            null);

        document.AddLine(1, 1m, 1m);
        document.Post(DocumentPostingRules.For(StockDocumentType.ManualEntry), DateTimeOffset.UtcNow);

        return document;
    }
}
