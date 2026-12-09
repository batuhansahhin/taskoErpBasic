namespace Tasko.Domain.Entities;

public class StockCard : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public int CategoryId { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? Barcode { get; set; }

    public int? ParentProductId { get; set; }

    public string? Color { get; set; }

    public string? Size { get; set; }

    public bool IsBundle { get; set; }

    public StockCardType CardType { get; set; }

    public string UnitCode { get; set; } = string.Empty;

    public bool CanPurchase { get; set; }

    public bool CanSell { get; set; }

    public decimal PurchaseVatRate { get; set; }

    public decimal SalesVatRate { get; set; }

    public decimal CriticalStockLevel { get; set; } = 3m;

    public decimal? MaxStockLevel { get; set; }

    public string? Description { get; set; }

    /// <summary>Alış fiyatı (TL); manuel girişte varsayılan birim maliyet.</summary>
    public decimal PurchasePrice { get; set; }

    /// <summary>Mağaza satış fiyatı (TL).</summary>
    public decimal StorePrice { get; set; }

    /// <summary>Web / vitrin satış fiyatı (TL); 0 ise mağaza fiyatı kullanılır.</summary>
    public decimal WebPrice { get; set; }

    public decimal PurchaseDiscountRate { get; set; }

    public decimal SalesDiscountRate { get; set; }

    public int? PreferredSupplierId { get; set; }

    public string? SupplierProductCode { get; set; }

    public bool IsActive { get; set; } = true;

    public string? Slug { get; set; }

    public string? WebDescription { get; set; }

    public bool IsPublishedOnB2C { get; set; }

    public bool IsFeaturedOnB2C { get; set; }

    public int B2CDisplayOrder { get; set; } = 100;

    public bool IsPublishedOnB2B { get; set; }

    /// <summary>Bayi (B2B) satış fiyatı (TL); 0 ise mağaza fiyatı kullanılır.</summary>
    public decimal DealerPrice { get; set; }

    public int B2BMinOrderQuantity { get; set; } = 1;

    public Company Company { get; set; } = null!;

    public StockCategory Category { get; set; } = null!;

    public StockCard? Parent { get; set; }

    public Supplier? PreferredSupplier { get; set; }
}
