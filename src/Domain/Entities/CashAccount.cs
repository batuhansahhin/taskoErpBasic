using Tasko.Domain.Enums;

namespace Tasko.Domain.Entities;

/// <summary>
/// TL kasa kartı (nakit veya şirket kredi kartı). Bakiye ayrı kolonda tutulmaz; finans fişi hareketlerinden hesaplanır.
/// </summary>
public class CashAccount : BaseAuditableEntity
{
    public const string DefaultAccountCategory = "100.01";

    public int CompanyId { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public CashAccountType AccountType { get; set; }

    public string AccountCategory { get; set; } = DefaultAccountCategory;

    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public Company Company { get; set; } = null!;
}
