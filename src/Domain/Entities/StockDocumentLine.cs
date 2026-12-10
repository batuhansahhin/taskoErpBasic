namespace Tasko.Domain.Entities;

public class StockDocumentLine : BaseEntity
{
    public int StockDocumentId { get; set; }

    public int StockCardId { get; set; }

    public decimal Quantity { get; set; }

    public decimal UnitCost { get; set; }

    public decimal UnitPrice { get; set; }

    /// <summary>Per-line stock direction for CountDiff (1 in / -1 out). Null = use document MovementSign.</summary>
    public int? MovementSign { get; set; }

    public decimal ChannelDeductionSnapshot { get; set; }

    public decimal NetProfitSnapshot { get; set; }

    /// <summary>Satır notu (örn. Excel'den gelen açıklama); en fazla 250 karakter.</summary>
    public string? Note { get; set; }

    public StockDocument StockDocument { get; set; } = null!;

    public StockCard StockCard { get; set; } = null!;
}
