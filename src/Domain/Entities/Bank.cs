namespace Tasko.Domain.Entities;

/// <summary>Banka kartı: bankanın kendisi (ad, SWIFT, kategori). IBAN'lı hesaplar <see cref="BankAccount"/> olarak buna bağlanır.</summary>
public class Bank : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary>İsteğe bağlı; girilirse geçerli BIC olmalı ve firma içinde tekildir.</summary>
    public string? SwiftCode { get; set; }

    public int CardCategoryId { get; set; }

    public bool IsActive { get; set; } = true;

    public Company Company { get; set; } = null!;

    public CardCategory CardCategory { get; set; } = null!;

    public List<BankAccount> Accounts { get; set; } = [];
}
