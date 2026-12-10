using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Exceptions;
using Tasko.Domain.Inventory;
using NUnit.Framework;
using Shouldly;

namespace Tasko.Domain.UnitTests.Inventory;

public class StoreSalePostingTests
{
    private static readonly DateTimeOffset PostedAt = new(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);

    [Test]
    public void StoreSaleDecreasesStockWithSfPrefixAndAllowsServiceLines()
    {
        var effect = DocumentPostingRules.For(StockDocumentType.StoreSale);

        effect.AffectsStock.ShouldBeTrue();
        effect.AffectsCurrentAccount.ShouldBeFalse();
        effect.StockSign.ShouldBe(-1);
        DocumentPostingRules.NumberPrefix(StockDocumentType.StoreSale).ShouldBe("SF");
        DocumentPostingRules.AllowsServiceLines(StockDocumentType.StoreSale).ShouldBeTrue();
        DocumentPostingRules.AllowsServiceLines(StockDocumentType.ManualOut).ShouldBeFalse();
    }

    [Test]
    public void ServiceLineCarriesVatButProducesNoStockMovement()
    {
        var sale = Sale();
        sale.AddLine(stockCardId: 10, quantity: 2m, unitCost: 300m, unitPrice: 600m, vatRate: 20m);
        sale.AddLine(stockCardId: 20, quantity: 1m, unitCost: 0m, unitPrice: 150m, isService: true, vatRate: 20m);
        sale.AddSalePayment(PaymentMethod.Cash, 1000m, cashAccountId: 1);
        sale.AddSalePayment(PaymentMethod.Card, 350m, bankAccountId: 2);

        var posting = sale.Post(DocumentPostingRules.For(StockDocumentType.StoreSale), PostedAt);

        sale.SalesTotal.ShouldBe(1350m);
        sale.Lines[0].VatAmount.ShouldBe(200m);
        sale.Lines[1].VatAmount.ShouldBe(25m);
        posting.StockEntries.Count.ShouldBe(1);
        posting.StockEntries.Single().StockCardId.ShouldBe(10);
    }

    [Test]
    public void PaymentsMustEqualSalesTotal()
    {
        var sale = Sale();
        sale.AddLine(stockCardId: 10, quantity: 1m, unitCost: 300m, unitPrice: 600m, vatRate: 20m);
        sale.AddSalePayment(PaymentMethod.Cash, 500m, cashAccountId: 1);

        Should.Throw<DocumentPostingException>(() => sale.Post(DocumentPostingRules.For(StockDocumentType.StoreSale), PostedAt))
            .Message.ShouldContain("Ödemeler toplamı");
        sale.Status.ShouldBe(DocumentStatus.Draft);
    }

    [Test]
    public void CreditSaleNeedsCustomer()
    {
        var sale = Sale();
        sale.AddLine(stockCardId: 10, quantity: 1m, unitCost: 300m, unitPrice: 600m);
        sale.AddSalePayment(PaymentMethod.Credit, 600m);

        Should.Throw<DocumentPostingException>(() => sale.Post(DocumentPostingRules.For(StockDocumentType.StoreSale), PostedAt))
            .Message.ShouldBe("Veresiye satışta müşteri seçilmeli.");

        sale.CustomerId = 5;
        sale.Post(DocumentPostingRules.For(StockDocumentType.StoreSale), PostedAt);
        sale.Status.ShouldBe(DocumentStatus.Posted);
    }

    [Test]
    public void PaymentAccountMustMatchMethod()
    {
        var sale = Sale();
        Should.Throw<DocumentPostingException>(() => sale.AddSalePayment(PaymentMethod.Cash, 10m, bankAccountId: 2));
        Should.Throw<DocumentPostingException>(() => sale.AddSalePayment(PaymentMethod.Card, 10m, cashAccountId: 1));
        Should.Throw<DocumentPostingException>(() => sale.AddSalePayment(PaymentMethod.Credit, 10m, cashAccountId: 1));
        Should.Throw<DocumentPostingException>(() => sale.AddSalePayment(PaymentMethod.Transfer, 10m, bankAccountId: 2));
        sale.Payments.ShouldBeEmpty();
    }

    [Test]
    public void ServiceLineIsRejectedOutsideStoreSale()
    {
        var manualOut = StockDocument.CreateDraft(1, StockDocumentType.ManualOut, "MC-000001", new DateOnly(2026, 12, 10), 7, null);

        Should.Throw<DocumentPostingException>(() => manualOut.AddLine(stockCardId: 20, quantity: 1m, unitCost: 0m, isService: true))
            .Message.ShouldBe("Hizmet kartı yalnız satış fişinde kullanılır.");
        Should.Throw<DocumentPostingException>(() => manualOut.AddSalePayment(PaymentMethod.Cash, 10m, cashAccountId: 1));
    }

    private static StockDocument Sale() =>
        StockDocument.CreateDraft(1, StockDocumentType.StoreSale, "SF-000001", new DateOnly(2026, 12, 10), 7, null);
}
