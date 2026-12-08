namespace Tasko.Domain.Entities;

public class B2CIntegrationConfig : BaseEntity
{
    public int CompanyId { get; set; }

    public bool IsStorefrontActive { get; set; } = true;

    public string? ApiKey { get; set; }

    public string? WebhookUrl { get; set; }

    public bool AutoSyncNewProducts { get; set; }

    /// <summary>Alias of AutoSyncNewProducts — new stock cards get a B2C listing row.</summary>
    public bool AutoCreateListingForNewProducts
    {
        get => AutoSyncNewProducts;
        set => AutoSyncNewProducts = value;
    }

    public int SyncIntervalMinutes { get; set; } = 60;

    public bool UnpublishWhenOutOfStock { get; set; }

    public bool HideUncategorizedProducts { get; set; } = true;

    public bool UseStorePriceWhenB2CPriceZero { get; set; } = true;

    public bool AllowCustomerCancelBeforeShipment { get; set; } = true;

    public int SafetyStockBuffer { get; set; }

    public int UnpaidWireTransferCancelHours { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public Company Company { get; set; } = null!;
}
