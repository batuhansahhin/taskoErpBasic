namespace Tasko.Domain.Entities;

public class MarketplaceOrderLine : BaseEntity
{
    public int MarketplaceOrderId { get; set; }

    public int StockCardId { get; set; }

    public string ExternalBarcode { get; set; } = string.Empty;

    public decimal Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    public MarketplaceOrder MarketplaceOrder { get; set; } = null!;

    public StockCard StockCard { get; set; } = null!;
}
