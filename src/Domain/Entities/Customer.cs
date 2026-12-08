using Tasko.Domain.Enums;

namespace Tasko.Domain.Entities;

public class Customer : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public PartyKind PartyKind { get; set; } = PartyKind.Company;

    public string? InvoiceCity { get; set; }

    public string? InvoiceDistrict { get; set; }

    public string? InvoiceAddress { get; set; }

    public string? Phone { get; set; }

    public decimal CreditLimit { get; set; }

    public string? Note { get; set; }

    public bool IsActive { get; set; } = true;

    public bool IsB2BDealer { get; set; }

    public string? DealerLoginCode { get; set; }

    public string? DealerPasswordHash { get; set; }

    public Company Company { get; set; } = null!;
}
