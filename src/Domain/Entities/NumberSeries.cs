namespace Tasko.Domain.Entities;

public class NumberSeries : BaseEntity
{
    public int CompanyId { get; set; }

    public string Key { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Prefix { get; set; } = string.Empty;

    public int Digits { get; set; }

    public Company Company { get; set; } = null!;
}
