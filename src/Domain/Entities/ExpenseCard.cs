namespace Tasko.Domain.Entities;

/// <summary>
/// Masraf kartı (gider, kategori 770). Miktar takibi yapmaz; yalnız masraf fişinde seçilir. Alış KDV oranı fiş satırına ön değer gelir.
/// Hareket görmüş kart silinmez.
/// </summary>
public class ExpenseCard : BaseAuditableEntity
{
    public const string DefaultAccountCategory = "770";

    public int CompanyId { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string AccountCategory { get; set; } = DefaultAccountCategory;

    /// <summary>Alış KDV oranı (%): 0, 1, 10 veya 20.</summary>
    public decimal PurchaseVatRate { get; set; }

    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public Company Company { get; set; } = null!;
}
