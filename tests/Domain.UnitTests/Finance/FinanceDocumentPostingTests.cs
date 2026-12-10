using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Exceptions;
using Tasko.Domain.Finance;
using NUnit.Framework;
using Shouldly;

namespace Tasko.Domain.UnitTests.Finance;

public class FinanceDocumentPostingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    [TestCase(FinanceDocumentType.Collection, FinanceAccountKind.Cash, FinanceSide.Debit)]
    [TestCase(FinanceDocumentType.Payment, FinanceAccountKind.Cash, FinanceSide.Credit)]
    [TestCase(FinanceDocumentType.IncomingTransfer, FinanceAccountKind.Bank, FinanceSide.Debit)]
    [TestCase(FinanceDocumentType.OutgoingTransfer, FinanceAccountKind.Bank, FinanceSide.Credit)]
    public void HeaderTypesPostWithHeaderOnTheirSideAndPartiesOnTheOther(FinanceDocumentType type, FinanceAccountKind headerKind, FinanceSide headerSide)
    {
        var rule = FinancePostingRules.For(type);
        rule.HeaderKinds.ShouldBe([headerKind]);
        rule.HeaderSide.ShouldBe(headerSide);
        rule.RequiresBalance.ShouldBeTrue();

        var partySide = headerSide == FinanceSide.Debit ? FinanceSide.Credit : FinanceSide.Debit;
        var document = Draft(type);
        document.AddLine(headerKind, 1, headerSide, 150m, isHeader: true);
        document.AddLine(FinanceAccountKind.Customer, 5, partySide, 100m);
        document.AddLine(FinanceAccountKind.Supplier, 6, partySide, 50m);

        document.Post(Now);

        document.Status.ShouldBe(DocumentStatus.Posted);
        document.TotalDebit.ShouldBe(150m);
        document.TotalCredit.ShouldBe(150m);
    }

    [TestCase(FinanceDocumentType.Collection, FinanceAccountKind.Cash, FinanceSide.Credit)]
    [TestCase(FinanceDocumentType.Collection, FinanceAccountKind.Bank, FinanceSide.Debit)]
    [TestCase(FinanceDocumentType.IncomingTransfer, FinanceAccountKind.Cash, FinanceSide.Debit)]
    [TestCase(FinanceDocumentType.OutgoingTransfer, FinanceAccountKind.Bank, FinanceSide.Debit)]
    public void WrongHeaderAccountOrSideIsRejected(FinanceDocumentType type, FinanceAccountKind headerKind, FinanceSide headerSide)
    {
        var document = Draft(type);
        document.AddLine(headerKind, 1, headerSide, 100m, isHeader: true);
        document.AddLine(FinanceAccountKind.Customer, 5, headerSide == FinanceSide.Debit ? FinanceSide.Credit : FinanceSide.Debit, 100m);

        Should.Throw<DocumentPostingException>(() => document.Post(Now)).Message.ShouldContain("Başlık satırı");
        document.Status.ShouldBe(DocumentStatus.Draft);
    }

    [Test]
    public void UnbalancedCollectionIsRejected()
    {
        var document = Draft(FinanceDocumentType.Collection);
        document.AddLine(FinanceAccountKind.Cash, 1, FinanceSide.Debit, 100m, isHeader: true);
        document.AddLine(FinanceAccountKind.Customer, 5, FinanceSide.Credit, 90m);

        Should.Throw<DocumentPostingException>(() => document.Post(Now)).Message.ShouldContain("dengeli değil");
    }

    [Test]
    public void DetailOnHeaderSideIsRejected()
    {
        var document = Draft(FinanceDocumentType.Payment);
        document.AddLine(FinanceAccountKind.Cash, 1, FinanceSide.Credit, 100m, isHeader: true);
        document.AddLine(FinanceAccountKind.Supplier, 6, FinanceSide.Credit, 100m);

        Should.Throw<DocumentPostingException>(() => document.Post(Now)).Message.ShouldContain("Detay satırı");
    }

    [Test]
    public void VirementMovesBetweenCashAndBankWhenBalanced()
    {
        var document = Draft(FinanceDocumentType.Virement);
        document.AddLine(FinanceAccountKind.Cash, 1, FinanceSide.Credit, 30m);
        document.AddLine(FinanceAccountKind.Bank, 2, FinanceSide.Debit, 30m);

        document.Post(Now);
        document.Status.ShouldBe(DocumentStatus.Posted);

        var unbalanced = Draft(FinanceDocumentType.Virement);
        unbalanced.AddLine(FinanceAccountKind.Cash, 1, FinanceSide.Credit, 30m);
        unbalanced.AddLine(FinanceAccountKind.Bank, 2, FinanceSide.Debit, 20m);
        Should.Throw<DocumentPostingException>(() => unbalanced.Post(Now));

        var single = Draft(FinanceDocumentType.Virement);
        single.AddLine(FinanceAccountKind.Cash, 1, FinanceSide.Credit, 30m);
        Should.Throw<DocumentPostingException>(() => single.Post(Now)).Message.ShouldContain("en az iki");
    }

    [Test]
    public void OpeningNeedsNoBalanceOrHeader()
    {
        var document = Draft(FinanceDocumentType.Opening);
        document.AddLine(FinanceAccountKind.Customer, 5, FinanceSide.Debit, 250m);
        document.AddLine(FinanceAccountKind.Cash, 1, FinanceSide.Debit, 40m);

        document.Post(Now);

        document.Status.ShouldBe(DocumentStatus.Posted);
        FinancePostingRules.For(FinanceDocumentType.Opening).RequiresBalance.ShouldBeFalse();

        var withHeader = Draft(FinanceDocumentType.Opening);
        withHeader.AddLine(FinanceAccountKind.Cash, 1, FinanceSide.Debit, 40m, isHeader: true);
        Should.Throw<DocumentPostingException>(() => withHeader.Post(Now));
    }

    [Test]
    public void PostedDocumentCannotChangeOrPostTwice()
    {
        var document = Draft(FinanceDocumentType.Collection);
        document.AddLine(FinanceAccountKind.Cash, 1, FinanceSide.Debit, 10m, isHeader: true);
        document.AddLine(FinanceAccountKind.Customer, 5, FinanceSide.Credit, 10m);
        document.Post(Now);

        Should.Throw<DocumentPostingException>(() => document.AddLine(FinanceAccountKind.Customer, 5, FinanceSide.Credit, 1m));
        Should.Throw<DocumentPostingException>(() => document.ClearLines());
        Should.Throw<DocumentPostingException>(() => document.Post(Now)).Message.ShouldBe("Fiş zaten işlendi.");
    }

    [Test]
    public void LineNeedsPositiveAmountAndAccount()
    {
        var document = Draft(FinanceDocumentType.Collection);

        Should.Throw<DocumentPostingException>(() => document.AddLine(FinanceAccountKind.Cash, 1, FinanceSide.Debit, 0m, isHeader: true));
        Should.Throw<DocumentPostingException>(() => document.AddLine(FinanceAccountKind.Cash, 0, FinanceSide.Debit, 5m, isHeader: true));
    }

    [TestCase(FinanceAccountKind.Cash)]
    [TestCase(FinanceAccountKind.Bank)]
    [TestCase(FinanceAccountKind.Supplier)]
    public void ExpenseDocumentCreditsPayerAndDebitsExpenseWithVatInside(FinanceAccountKind payer)
    {
        var document = Draft(FinanceDocumentType.Expense);
        document.AddLine(payer, 1, FinanceSide.Credit, 120m, isHeader: true);
        var line = document.AddLine(FinanceAccountKind.Expense, 9, FinanceSide.Debit, 120m, vatRate: 20m);

        document.Post(Now);

        line.VatAmount.ShouldBe(20m);
        line.ExpenseCardId.ShouldBe(9);
        document.Status.ShouldBe(DocumentStatus.Posted);
    }

    [Test]
    public void ExpenseCardOnlyInExpenseDocumentAndVatOnlyOnExpenseLine()
    {
        var collection = Draft(FinanceDocumentType.Collection);
        collection.AddLine(FinanceAccountKind.Cash, 1, FinanceSide.Debit, 50m, isHeader: true);
        collection.AddLine(FinanceAccountKind.Expense, 9, FinanceSide.Credit, 50m);
        Should.Throw<DocumentPostingException>(() => collection.Post(Now)).Message.ShouldContain("Detay satırı");

        var virement = Draft(FinanceDocumentType.Virement);
        virement.AddLine(FinanceAccountKind.Cash, 1, FinanceSide.Credit, 50m);
        virement.AddLine(FinanceAccountKind.Expense, 9, FinanceSide.Debit, 50m);
        Should.Throw<DocumentPostingException>(() => virement.Post(Now));

        var expense = Draft(FinanceDocumentType.Expense);
        Should.Throw<DocumentPostingException>(() => expense.AddLine(FinanceAccountKind.Cash, 1, FinanceSide.Credit, 50m, isHeader: true, vatRate: 20m));

        // Sprint 8.3: pazaryeri kesintisi cariden düşülür; cari masraf fişinin alacak başlığı olabilir.
        var marketplaceDeduction = Draft(FinanceDocumentType.Expense);
        marketplaceDeduction.AddLine(FinanceAccountKind.Customer, 5, FinanceSide.Credit, 50m, isHeader: true);
        marketplaceDeduction.AddLine(FinanceAccountKind.Expense, 9, FinanceSide.Debit, 50m);
        Should.NotThrow(() => marketplaceDeduction.Post(Now));

        var customerOnDebit = Draft(FinanceDocumentType.Expense);
        customerOnDebit.AddLine(FinanceAccountKind.Customer, 5, FinanceSide.Debit, 50m, isHeader: true);
        customerOnDebit.AddLine(FinanceAccountKind.Expense, 9, FinanceSide.Credit, 50m);
        Should.Throw<DocumentPostingException>(() => customerOnDebit.Post(Now)).Message.ShouldContain("Başlık satırı");

        var customerAsExpense = Draft(FinanceDocumentType.Expense);
        customerAsExpense.AddLine(FinanceAccountKind.Cash, 1, FinanceSide.Credit, 50m, isHeader: true);
        customerAsExpense.AddLine(FinanceAccountKind.Customer, 5, FinanceSide.Debit, 50m);
        Should.Throw<DocumentPostingException>(() => customerAsExpense.Post(Now)).Message.ShouldContain("Detay satırı");
    }

    private static FinanceDocument Draft(FinanceDocumentType type) =>
        FinanceDocument.CreateDraft(1, type, "TH000001", new DateOnly(2026, 12, 10), null);
}
