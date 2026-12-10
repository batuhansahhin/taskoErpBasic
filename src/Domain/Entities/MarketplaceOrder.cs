namespace Tasko.Domain.Entities;

public class MarketplaceOrder : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public string OrderNumber { get; set; } = string.Empty;

    public SalesChannel Channel { get; set; }

    public DateOnly OrderDate { get; set; }

    public string CustomerName { get; set; } = string.Empty;

    public string? City { get; set; }

    public string? District { get; set; }

    public string? CargoTrackingCode { get; set; }

    public string? Phone { get; set; }

    public decimal ShippingFee { get; set; }

    public string? CouponCode { get; set; }

    public decimal DiscountAmount { get; set; }

    public string? PaymentMethod { get; set; }

    public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.None;

    public string? PaymentToken { get; set; }

    public bool TransferReceived { get; set; }

    /// <summary>Satış ERP'ye (cari borç, varsa tahsilat) işlendiği an; boşsa henüz işlenmedi. Tekrar işlemeyi engeller.</summary>
    public DateTimeOffset? SaleRecordedAt { get; set; }

    public DeliveryMethod DeliveryMethod { get; set; } = DeliveryMethod.Cargo;

    /// <summary>Kargolu vitrin siparişinin taşıyıcısı; mağazadan teslimde boştur.</summary>
    public int? CarrierId { get; set; }

    public Carrier? Carrier { get; set; }

    public bool WantGiftPackage { get; set; }

    public string? GiftNote { get; set; }

    public string? InvoiceType { get; set; }

    public string? TaxId { get; set; }

    public string? CompanyTitle { get; set; }

    public bool ReturnRequested { get; set; }

    public string? ReturnRequestNote { get; set; }

    public DateTimeOffset? ReturnRequestedAt { get; set; }

    public int? StorefrontCustomerId { get; set; }

    public MarketplaceOrderStatus Status { get; set; } = MarketplaceOrderStatus.New;

    public int? StockDocumentId { get; set; }

    public List<MarketplaceOrderLine> Lines { get; set; } = [];

    public StockDocument StockDocument { get; set; } = null!;

    public StorefrontCustomer? StorefrontCustomer { get; set; }
}
