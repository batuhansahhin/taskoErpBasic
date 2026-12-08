namespace Tasko.Domain.Entities;

public class IntegrationLog : BaseEntity
{
    public int CompanyId { get; set; }

    public int? MarketplaceCredentialId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public SalesChannel Channel { get; set; }

    public string StoreName { get; set; } = string.Empty;

    public MarketplaceOperationType OperationType { get; set; }

    public bool IsSuccess { get; set; }

    public string FriendlyMessage { get; set; } = string.Empty;

    public string? TechnicalDetail { get; set; }
}
