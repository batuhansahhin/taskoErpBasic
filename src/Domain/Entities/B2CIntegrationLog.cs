namespace Tasko.Domain.Entities;

public class B2CIntegrationLog : BaseEntity
{
    public int CompanyId { get; set; }

    public string Source { get; set; } = string.Empty;

    public string Operation { get; set; } = string.Empty;

    public int AffectedRecords { get; set; }

    public bool IsSuccess { get; set; }

    public string? Detail { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
