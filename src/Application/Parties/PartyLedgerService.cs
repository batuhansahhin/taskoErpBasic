using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Parties;

/// <summary>Cari hareketin belge bağlantısı ve açıklaması.</summary>
public sealed record PartyLedgerReference(
    string? DocumentNo = null,
    int? StockDocumentId = null,
    PaymentMethod? PaymentMethod = null,
    string? Note = null,
    int? FinanceDocumentId = null);

/// <summary>
/// Müşteri ve tedarikçi cari defterine yazmanın tek yolu (Sprint 2.2). Borç/alacak işareti hareket tipinden
/// burada belirlenir: çağıran pozitif tutar verir; tahsilat, ödeme ve iade alacağı eksiye çevrilir.
/// Devir bakiyesi kullanıcının verdiği işaretle yazılır. Stok fişi cari üretmez; bu servis ayrı çağrılır.
/// </summary>
public interface IPartyLedgerService
{
    CustomerLedgerEntry RecordCustomer(
        int companyId, int customerId, CustomerLedgerEntryType type, DateOnly date, decimal amount, PartyLedgerReference? reference = null);

    SupplierLedgerEntry RecordSupplier(
        int companyId, int supplierId, SupplierLedgerEntryType type, DateOnly date, decimal amount, PartyLedgerReference? reference = null);
}

public sealed class PartyLedgerService : IPartyLedgerService
{
    private readonly IApplicationDbContext _context;

    public PartyLedgerService(IApplicationDbContext context) => _context = context;

    public CustomerLedgerEntry RecordCustomer(
        int companyId, int customerId, CustomerLedgerEntryType type, DateOnly date, decimal amount, PartyLedgerReference? reference = null)
    {
        var entry = new CustomerLedgerEntry
        {
            CompanyId = companyId,
            CustomerId = customerId,
            EntryType = type,
            TransactionDate = date,
            Amount = Signed(type, amount),
            PaymentMethod = reference?.PaymentMethod,
            StockDocumentId = reference?.StockDocumentId,
            FinanceDocumentId = reference?.FinanceDocumentId,
            DocumentNo = reference?.DocumentNo,
            Note = Clean(reference?.Note)
        };
        _context.CustomerLedgerEntries.Add(entry);
        return entry;
    }

    public SupplierLedgerEntry RecordSupplier(
        int companyId, int supplierId, SupplierLedgerEntryType type, DateOnly date, decimal amount, PartyLedgerReference? reference = null)
    {
        var entry = new SupplierLedgerEntry
        {
            CompanyId = companyId,
            SupplierId = supplierId,
            EntryType = type,
            TransactionDate = date,
            Amount = Signed(type, amount),
            PaymentMethod = reference?.PaymentMethod,
            StockDocumentId = reference?.StockDocumentId,
            FinanceDocumentId = reference?.FinanceDocumentId,
            DocumentNo = reference?.DocumentNo,
            Note = Clean(reference?.Note)
        };
        _context.SupplierLedgerEntries.Add(entry);
        return entry;
    }

    /// <summary>Müşteri: satış borçlandırır (+), tahsilat ve iade alacaklandırır (−).</summary>
    public static decimal Signed(CustomerLedgerEntryType type, decimal amount) => type switch
    {
        CustomerLedgerEntryType.CreditSale => amount,
        CustomerLedgerEntryType.Collection or CustomerLedgerEntryType.ReturnCredit => -amount,
        CustomerLedgerEntryType.OpeningBalance or CustomerLedgerEntryType.FinanceDocument => amount,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

    /// <summary>Tedarikçi: alım borcu (+), ödeme (−).</summary>
    public static decimal Signed(SupplierLedgerEntryType type, decimal amount) => type switch
    {
        SupplierLedgerEntryType.PurchasePayable => amount,
        SupplierLedgerEntryType.Payment => -amount,
        SupplierLedgerEntryType.OpeningBalance or SupplierLedgerEntryType.FinanceDocument => amount,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

    private static string? Clean(string? note) => string.IsNullOrWhiteSpace(note) ? null : note.Trim();
}
