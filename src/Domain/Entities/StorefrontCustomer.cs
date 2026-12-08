namespace Tasko.Domain.Entities;

public class StorefrontCustomer : BaseEntity
{
    public int CompanyId { get; set; }

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? Phone { get; set; }

    public string PasswordHash { get; set; } = string.Empty;

    public string? TaxId { get; set; }

    public string? TaxOffice { get; set; }

    public string? CompanyTitle { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public List<StorefrontCustomerAddress> Addresses { get; set; } = [];

    public List<StorefrontFavorite> Favorites { get; set; } = [];

    public Company Company { get; set; } = null!;
}
