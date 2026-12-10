using Tasko.Domain.Enums;

namespace Tasko.Domain.Entities;

/// <summary>
/// Tedarikçi cari defteri. Alım borcu pozitif, ödeme negatiftir.
/// </summary>
public class SupplierLedgerEntry : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public int SupplierId { get; set; }

    public SupplierLedgerEntryType EntryType { get; set; }

    public DateOnly TransactionDate { get; set; }

    public decimal Amount { get; set; }

    public PaymentMethod? PaymentMethod { get; set; }

    public int? StockDocumentId { get; set; }

    public string? Note { get; set; }

    /// <summary>Satırı üreten finans fişi (tahsilat, tediye, havale, virman, cari devir).</summary>
    public int? FinanceDocumentId { get; set; }

    public FinanceDocument? FinanceDocument { get; set; }

    public string? DocumentNo { get; set; }

    public Company Company { get; set; } = null!;

    public Supplier Supplier { get; set; } = null!;

    public StockDocument? StockDocument { get; set; }
}
