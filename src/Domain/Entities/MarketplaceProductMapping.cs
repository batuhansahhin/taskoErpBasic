namespace Tasko.Domain.Entities;

public class MarketplaceProductMapping : BaseEntity
{
    public int CompanyId { get; set; }

    public int StockCardId { get; set; }

    public SalesChannel Channel { get; set; }

    public string? ExternalSku { get; set; }

    public string ExternalBarcode { get; set; } = string.Empty;

    public decimal LastSyncedQuantity { get; set; }

    public DateTimeOffset? LastSyncAt { get; set; }

    public MarketplaceSyncStatus SyncStatus { get; set; } = MarketplaceSyncStatus.Queued;

    public StockCard StockCard { get; set; } = null!;
}
