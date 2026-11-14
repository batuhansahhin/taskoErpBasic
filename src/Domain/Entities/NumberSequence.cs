namespace ErpLite.Domain.Entities;

public class NumberSequence : BaseEntity
{
    public int CompanyId { get; set; }

    public string DocumentType { get; set; } = string.Empty;

    public int LastNumber { get; set; }
}
