namespace Tasko.Domain.Entities;

public class StockCategory : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public int? ParentId { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public StockCardType CardType { get; set; }

    public string UnitCode { get; set; } = string.Empty;

    public bool CanPurchase { get; set; }

    public bool CanSell { get; set; }

    public decimal PurchaseVatRate { get; set; }

    public decimal SalesVatRate { get; set; }

    public decimal DefaultVatRate { get; set; } = 20m;

    public decimal DefaultPackagingCost { get; set; }

    public decimal DefaultCommissionRate { get; set; }

    /// <summary>When false, category is hidden from the B2C storefront menu.</summary>
    public bool IsVisibleOnB2C { get; set; } = true;

    /// <summary>Menu sort order on the B2C storefront (lower first).</summary>
    public int B2CMenuOrder { get; set; } = 100;

    /// <summary>Optional collection badge / balloon label shown on the storefront (e.g. Yeni, Hediye).</summary>
    public string? CollectionBadge { get; set; }

    public Company Company { get; set; } = null!;

    public StockCategory? Parent { get; set; }
}
