namespace Tasko.Domain.Entities;

public class MarketplaceCredential : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public SalesChannel Channel { get; set; }

    public string StoreName { get; set; } = string.Empty;

    public string SupplierOrMerchantId { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;

    public string ApiSecret { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    public bool IsSandbox { get; set; }

    public int SyncIntervalMinutes { get; set; } = 2;

    public DateTime? NextSyncAt { get; set; }

    public DateTimeOffset? LastOrderSyncAt { get; set; }

    public DateTimeOffset? LastStockSyncAt { get; set; }

    public string? LastErrorMessage { get; set; }
}
