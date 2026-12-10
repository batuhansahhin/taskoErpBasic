using Tasko.Domain.Enums;

namespace Tasko.Application.Parties;

/// <summary>
/// Cari defter tutarının Borç/Alacak yönü ve hareket türü adı. Kart içi özet raporlar ve Cari Hareket Listesi aynı kuralı kullanır.
/// Müşteri: pozitif tutar müşterinin borcu (Borç), negatif tutar Alacak. Tedarikçi: pozitif tutar bizim borcumuz (Alacak), negatif tutar Borç.
/// </summary>
public static class PartyLedgerDirection
{
    public static readonly string[] CustomerCategories = ["Satış", "Tahsilat", "İade", "Cari Devir", "Finans Fişi"];

    public static readonly string[] SupplierCategories = ["Alım", "Ödeme", "Cari Devir", "Finans Fişi"];

    public static (decimal Debit, decimal Credit) Customer(decimal amount) =>
        (amount > 0 ? amount : 0m, amount < 0 ? -amount : 0m);

    public static (decimal Debit, decimal Credit) Supplier(decimal amount) =>
        (amount < 0 ? -amount : 0m, amount > 0 ? amount : 0m);

    public static string Category(CustomerLedgerEntryType type) => type switch
    {
        CustomerLedgerEntryType.CreditSale => "Satış",
        CustomerLedgerEntryType.Collection => "Tahsilat",
        CustomerLedgerEntryType.ReturnCredit => "İade",
        CustomerLedgerEntryType.OpeningBalance => "Cari Devir",
        CustomerLedgerEntryType.FinanceDocument => "Finans Fişi",
        _ => "Diğer"
    };

    public static string Category(SupplierLedgerEntryType type) => type switch
    {
        SupplierLedgerEntryType.PurchasePayable => "Alım",
        SupplierLedgerEntryType.Payment => "Ödeme",
        SupplierLedgerEntryType.OpeningBalance => "Cari Devir",
        SupplierLedgerEntryType.FinanceDocument => "Finans Fişi",
        _ => "Diğer"
    };
}
