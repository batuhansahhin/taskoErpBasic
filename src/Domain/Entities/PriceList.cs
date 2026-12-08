namespace Tasko.Domain.Entities;

public class PriceList : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public PriceKind Kind { get; set; }

    public string CurrencyCode { get; set; } = "TRY";

    public DateOnly? ValidFrom { get; set; }

    public DateOnly? ValidTo { get; set; }

    public bool IsActive { get; set; } = true;

    public string? Description { get; set; }

    public Company Company { get; set; } = null!;

    public ICollection<PriceListItem> Items { get; set; } = new List<PriceListItem>();
}
