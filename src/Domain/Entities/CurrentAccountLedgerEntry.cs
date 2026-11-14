namespace ErpLite.Domain.Entities;

/// <summary>
/// Cari defteri. Stok fişi buraya yazmaz. Fatura ve finans fişi aynı tabloya yazar.
/// </summary>
public class CurrentAccountLedgerEntry : BaseEntity
{
    public int CompanyId { get; set; }

    public int? StockDocumentId { get; set; }

    public decimal Debit { get; set; }

    public decimal Credit { get; set; }

    public string? Description { get; set; }
}
