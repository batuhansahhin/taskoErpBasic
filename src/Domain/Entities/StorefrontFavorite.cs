namespace Tasko.Domain.Entities;

public class StorefrontFavorite : BaseEntity
{
    public int CustomerId { get; set; }

    public int StockCardId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public StorefrontCustomer Customer { get; set; } = null!;

    public StockCard StockCard { get; set; } = null!;
}
