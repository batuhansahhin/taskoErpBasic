using Tasko.Domain.Enums;

namespace Tasko.Domain.Entities;

/// <summary>
/// Mahalle veresiyesi defteri. Borç artışı pozitif, tahsilat negatiftir.
/// Stok fişi bu tabloya posting ile yazmaz; veresiye satışı kasa komutu aynı transaction içinde ekler.
/// </summary>
public class CustomerLedgerEntry : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public int CustomerId { get; set; }

    public CustomerLedgerEntryType EntryType { get; set; }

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

    public Customer Customer { get; set; } = null!;

    public StockDocument? StockDocument { get; set; }
}
