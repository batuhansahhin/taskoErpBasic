namespace Tasko.Domain.Entities;

public class MarketplaceOrderLine : BaseEntity
{
    public int MarketplaceOrderId { get; set; }

    public int StockCardId { get; set; }

    public string ExternalBarcode { get; set; } = string.Empty;

    public decimal Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    /// <summary>
    /// Sprint 8.3: pazaryerinin bu satır için hakedişten kestiği toplam tutar (komisyon, kargo, hizmet bedeli, stopaj).
    /// Sipariş geldiğinde kanal ayarından hesaplanıp saklanır; sonraki ayar değişikliği etkilemez.
    /// </summary>
    public decimal SettlementDeduction { get; set; }

    public MarketplaceOrder MarketplaceOrder { get; set; } = null!;

    public StockCard StockCard { get; set; } = null!;
}
