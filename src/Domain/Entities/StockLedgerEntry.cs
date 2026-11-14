namespace ErpLite.Domain.Entities;

public class StockLedgerEntry : BaseEntity
{
    public int CompanyId { get; set; }

    public int StockDocumentId { get; set; }

    public int StockDocumentLineId { get; set; }

    public int StockCardId { get; set; }

    public int WarehouseId { get; set; }

    public StockDocumentType DocumentType { get; set; }

    public decimal Quantity { get; set; }

    public static StockLedgerEntry From(StockDocument document, StockDocumentLine line, int stockSign)
    {
        return new StockLedgerEntry
        {
            CompanyId = document.CompanyId,
            StockDocumentId = document.Id,
            StockDocumentLineId = line.Id,
            StockCardId = line.StockCardId,
            WarehouseId = document.WarehouseId,
            DocumentType = document.DocumentType,
            Quantity = line.Quantity * stockSign
        };
    }
}
