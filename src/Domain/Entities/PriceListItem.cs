namespace Tasko.Domain.Entities;

public class PriceListItem : BaseAuditableEntity
{
    public int PriceListId { get; set; }

    public int StockCardId { get; set; }

    public decimal UnitPrice { get; set; }

    public decimal DiscountRate { get; set; }

    public PriceList PriceList { get; set; } = null!;

    public StockCard StockCard { get; set; } = null!;
}
