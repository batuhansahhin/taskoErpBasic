using Tasko.Domain.Enums;

namespace Tasko.Domain.Entities;

/// <summary>Stok dışı kartların (şimdilik banka kartı) kategorisi; kod hesap planı koduna benzer (102.01).</summary>
public class CardCategory : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public CardCategoryKind Kind { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public Company Company { get; set; } = null!;
}
