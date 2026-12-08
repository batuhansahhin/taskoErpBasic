namespace Tasko.Domain.Entities;

public class CampaignTarget : BaseEntity
{
    public int CampaignId { get; set; }

    public int? StockCardId { get; set; }

    public int? CategoryId { get; set; }

    public Campaign Campaign { get; set; } = null!;

    public StockCard? StockCard { get; set; }

    public StockCategory? Category { get; set; }
}
