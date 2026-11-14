namespace ErpLite.Domain.Entities;

public class Warehouse : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public Company Company { get; set; } = null!;
}
