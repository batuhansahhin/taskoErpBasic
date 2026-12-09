using Tasko.Domain.Enums;

namespace Tasko.Domain.Entities;

/// <summary>
/// TL banka hesabı (vadesiz, vadeli veya kredili mevduat); bir banka kartına bağlıdır. Güncel bakiye ayrı kolonda tutulmaz; BankTransactions toplamından hesaplanır.
/// </summary>
public class BankAccount : BaseAuditableEntity
{
    public const string DefaultAccountCategory = "102.01";

    public int CompanyId { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public int BankId { get; set; }

    public string? BranchName { get; set; }

    public string Iban { get; set; } = string.Empty;

    /// <summary>Vadeli hesapta isteğe bağlı vade bitiş tarihi.</summary>
    public DateOnly? MaturityDate { get; set; }

    /// <summary>Kredili mevduat (Credit) hesabında zorunlu limit.</summary>
    public decimal? OverdraftLimit { get; set; }

    public BankAccountType AccountType { get; set; } = BankAccountType.Checking;

    /// <summary>İsteğe bağlı hesap kategorisi (örn. 102.01 Vadesiz); hesap kodu buna göre üretilir.</summary>
    public int? CardCategoryId { get; set; }

    /// <summary>E-belge çıktısına banka bilgisi eklensin mi (e-arşiv maddesinde kullanılır).</summary>
    public bool IsEDocument { get; set; }

    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public Company Company { get; set; } = null!;

    public Bank Bank { get; set; } = null!;

    public CardCategory? CardCategory { get; set; }

    public List<BankTransaction> Transactions { get; set; } = [];
}
