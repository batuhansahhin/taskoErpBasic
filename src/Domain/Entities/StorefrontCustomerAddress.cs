namespace Tasko.Domain.Entities;

public class StorefrontCustomerAddress : BaseEntity
{
    public int CustomerId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string RecipientName { get; set; } = string.Empty;

    public string? Phone { get; set; }

    public string City { get; set; } = string.Empty;

    public string? District { get; set; }

    public string FullAddress { get; set; } = string.Empty;

    public bool IsDefault { get; set; }

    public StorefrontCustomer Customer { get; set; } = null!;
}
