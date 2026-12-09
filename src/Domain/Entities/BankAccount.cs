using Tasko.Domain.Enums;

namespace Tasko.Domain.Entities;

/// <summary>
/// TL banka hesabı kartı (Basic: yalnız vadesiz). Güncel bakiye ayrı kolonda tutulmaz; BankTransactions toplamından hesaplanır.
/// </summary>
public class BankAccount : BaseAuditableEntity
{
    public const string DefaultAccountCategory = "102.01";

    public int CompanyId { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string BankName { get; set; } = string.Empty;

    public string? BranchName { get; set; }

    public string Iban { get; set; } = string.Empty;

    public BankAccountType AccountType { get; set; } = BankAccountType.Checking;

    public string AccountCategory { get; set; } = DefaultAccountCategory;

    /// <summary>E-belge çıktısına banka bilgisi eklensin mi (e-arşiv maddesinde kullanılır).</summary>
    public bool IsEDocument { get; set; }

    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public Company Company { get; set; } = null!;

    public List<BankTransaction> Transactions { get; set; } = [];
}
