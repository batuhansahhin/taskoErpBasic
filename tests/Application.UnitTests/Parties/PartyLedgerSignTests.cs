using NUnit.Framework;
using Shouldly;
using Tasko.Application.Parties;
using Tasko.Domain.Enums;

namespace Tasko.Application.UnitTests.Parties;

/// <summary>Sprint 2.2: cari borç/alacak işareti yalnızca PartyLedgerService'te belirlenir.</summary>
public class PartyLedgerSignTests
{
    [TestCase(CustomerLedgerEntryType.CreditSale, 100, 100)]
    [TestCase(CustomerLedgerEntryType.Collection, 100, -100)]
    [TestCase(CustomerLedgerEntryType.ReturnCredit, 100, -100)]
    [TestCase(CustomerLedgerEntryType.OpeningBalance, -250, -250)]
    public void CustomerSigns(CustomerLedgerEntryType type, decimal amount, decimal expected)
        => PartyLedgerService.Signed(type, amount).ShouldBe(expected);

    [TestCase(SupplierLedgerEntryType.PurchasePayable, 80, 80)]
    [TestCase(SupplierLedgerEntryType.Payment, 80, -80)]
    [TestCase(SupplierLedgerEntryType.OpeningBalance, 40, 40)]
    public void SupplierSigns(SupplierLedgerEntryType type, decimal amount, decimal expected)
        => PartyLedgerService.Signed(type, amount).ShouldBe(expected);

    [Test]
    public void EveryEntryTypeHasASignRule()
    {
        foreach (var type in Enum.GetValues<CustomerLedgerEntryType>())
        {
            Should.NotThrow(() => PartyLedgerService.Signed(type, 1m));
        }

        foreach (var type in Enum.GetValues<SupplierLedgerEntryType>())
        {
            Should.NotThrow(() => PartyLedgerService.Signed(type, 1m));
        }
    }
}
