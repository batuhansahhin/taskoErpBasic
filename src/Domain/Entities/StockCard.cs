namespace ErpLite.Domain.Entities;

public class StockCard : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string UnitCode { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public Company Company { get; set; } = null!;
}
