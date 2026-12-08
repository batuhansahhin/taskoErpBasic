namespace Tasko.Domain.Entities;

public class StockCardPrice : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public int StockCardId { get; set; }

    public PriceKind Kind { get; set; }

    public string CurrencyCode { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    public DateOnly ValidFrom { get; set; }

    public int? SupplierId { get; set; }

    public int? CustomerId { get; set; }

    public StockCard StockCard { get; set; } = null!;

    public Supplier? Supplier { get; set; }

    public Customer? Customer { get; set; }
}
