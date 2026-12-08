namespace Tasko.Domain.Entities;

public class Campaign : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public string Name { get; set; } = string.Empty;

    public CampaignChannelScope ChannelScope { get; set; }

    public CampaignDiscountType DiscountType { get; set; }

    public decimal DiscountValue { get; set; }

    public int? BuyQuantity { get; set; }

    public int? PayQuantity { get; set; }

    public decimal? MinCartAmount { get; set; }

    public CampaignTargetMode TargetMode { get; set; }

    public DateTimeOffset StartsAt { get; set; }

    public DateTimeOffset EndsAt { get; set; }

    public bool IsActive { get; set; } = true;

    public List<CampaignTarget> Targets { get; set; } = [];

    public Company Company { get; set; } = null!;
}
