namespace Tasko.Domain.Entities;

public class MarketplaceStockSync : BaseEntity
{
    public const string Queued = "Queued";

    public const string Synced = "Synced";

    public int CompanyId { get; set; }

    public int StockCardId { get; set; }

    public int WarehouseId { get; set; }

    public decimal Quantity { get; set; }

    public string Status { get; set; } = Queued;
}
