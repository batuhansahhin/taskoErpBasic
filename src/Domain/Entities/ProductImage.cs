namespace Tasko.Domain.Entities;

public class ProductImage : BaseEntity
{
    public int ProductId { get; set; }

    public string ImageUrl { get; set; } = string.Empty;

    public int DisplayOrder { get; set; }

    public bool IsCover { get; set; }

    public StockCard Product { get; set; } = null!;
}
