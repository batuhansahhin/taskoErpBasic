namespace Tasko.Domain.Entities;

public class B2CProductListing : BaseEntity
{
    public int ProductId { get; set; }

    public string? ExternalSku { get; set; }

    public bool IsPublished { get; set; }

    public decimal B2CPrice { get; set; }

    public decimal? CompareAtPrice { get; set; }

    public bool IsFeatured { get; set; }

    public int DisplayOrder { get; set; } = 100;

    public string? CustomTitle { get; set; }

    public string SyncSource { get; set; } = "Panel";

    public DateTimeOffset? LastSyncedAt { get; set; }

    public StockCard Product { get; set; } = null!;
}
