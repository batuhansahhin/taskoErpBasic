using ErpLite.Domain.Entities;
using ErpLite.Domain.Enums;
using ErpLite.Domain.Exceptions;
using ErpLite.Domain.Inventory;
using NUnit.Framework;
using Shouldly;

namespace ErpLite.Domain.UnitTests.Inventory;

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
        posting.StockEntries.ShouldAllBe(entry => entry.WarehouseId == 7);
        posting.CurrentAccountEntries.ShouldBeEmpty();
    }

    [Test]
    public void PostingTwiceIsRejected()
    {
        var document = PostedManualEntry();

        Should.Throw<DocumentPostingException>(() =>
            document.Post(DocumentPostingRules.For(StockDocumentType.ManualEntry), DateTimeOffset.UtcNow));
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
