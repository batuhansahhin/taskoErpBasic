namespace Tasko.Domain.Entities;

public class StockSalesPlace : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public int StockCardId { get; set; }

    public int CustomerId { get; set; }

    public string CustomerStockCode { get; set; } = string.Empty;

    public StockCard StockCard { get; set; } = null!;

    public Customer Customer { get; set; } = null!;
}
