namespace ErpLite.Domain.Entities;

public class StockDocumentLine : BaseEntity
{
    public int StockDocumentId { get; set; }

    public int StockCardId { get; set; }

    public decimal Quantity { get; set; }

    public decimal UnitCost { get; set; }

    public StockDocument StockDocument { get; set; } = null!;

    public StockCard StockCard { get; set; } = null!;
}
