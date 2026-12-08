namespace Tasko.Domain.Entities;

public class StockSupplyPlace : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public int StockCardId { get; set; }

    public int SupplierId { get; set; }

    public string SupplierStockCode { get; set; } = string.Empty;

    public StockCard StockCard { get; set; } = null!;

    public Supplier Supplier { get; set; } = null!;
}
