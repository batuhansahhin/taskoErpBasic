namespace Tasko.Domain.Entities;

public class StockCardBarcode : BaseEntity
{
    public int CompanyId { get; set; }

    public int StockCardId { get; set; }

    public string Barcode { get; set; } = string.Empty;

    public StockCard StockCard { get; set; } = null!;
}
