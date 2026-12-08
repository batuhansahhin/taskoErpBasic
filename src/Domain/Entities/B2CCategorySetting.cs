namespace Tasko.Domain.Entities;

public class B2CCategorySetting : BaseEntity
{
    public int CategoryId { get; set; }

    public bool IsVisibleOnB2C { get; set; } = true;

    public string? B2CDisplayName { get; set; }

    public int MenuOrder { get; set; } = 100;

    public string? CoverImageUrl { get; set; }

    public bool ShowAsCollectionBubble { get; set; }

    public StockCategory Category { get; set; } = null!;
}
