using Tasko.Domain.Enums;

namespace Tasko.Domain.Entities;

public class EArchiveCredential : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public EArchiveProvider Provider { get; set; }

    public string BaseUrl { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;

    public string ApiSecret { get; set; } = string.Empty;

    public string CompanyOrSupplierId { get; set; } = string.Empty;

    public Company Company { get; set; } = null!;
}
