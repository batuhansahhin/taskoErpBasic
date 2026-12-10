namespace Tasko.Domain.Entities;

public class Company : BaseAuditableEntity
{
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? TaxNumber { get; set; }

    public int QuantityPrecision { get; set; }

    public int PricePrecision { get; set; } = 2;

    /// <summary>Belge fiyat ön değeri. false (varsayılan): fiyatlar KDV dahil; true: KDV hariç girilir.</summary>
    public bool PricesExcludeVat { get; set; }

    public decimal B2CShippingFee { get; set; }

    public decimal B2CFreeShippingThreshold { get; set; }

    public string? B2CBankAccountInfo { get; set; }

    /// <summary>Vitrin kart ve havale tahsilatlarının işlendiği banka hesabı (Sprint 7).</summary>
    public int? B2CCollectionBankAccountId { get; set; }

    public BankAccount? B2CCollectionBankAccount { get; set; }

    /// <summary>Vitrinde "Mağazadan Teslim" seçeneği açık mı.</summary>
    public bool B2CStorePickupEnabled { get; set; }

    public bool HideUncategorizedProducts { get; set; } = true;

    public bool HideOutOfStockProducts { get; set; } = true;

    public int SafetyStockBuffer { get; set; }

    public string? StorefrontTitle { get; set; }

    public string? AnnouncementText { get; set; }

    public string? HeroBannerText { get; set; }

    public string? LogoUrl { get; set; }

    /// <summary>Storefront brand primary color as #RRGGBB.</summary>
    public string? PrimaryColor { get; set; }

    public string? ContactAddress { get; set; }

    public string? ContactPhone { get; set; }

    public string? ContactEmail { get; set; }

    public string? TaxOffice { get; set; }

    public string? AboutText { get; set; }

    public string? DeliveryReturnsText { get; set; }

    public string? DistanceSalesText { get; set; }

    public string? KvkkText { get; set; }
}
