using Tasko.Domain.Enums;

namespace Tasko.Domain.Entities;

/// <summary>
/// TL banka hesabı kartı. Güncel bakiye ayrı kolonda tutulmaz; BankTransactions toplamından hesaplanır.
/// </summary>
public class BankAccount : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string BankName { get; set; } = string.Empty;

    public string Iban { get; set; } = string.Empty;

    public BankAccountType AccountType { get; set; } = BankAccountType.Checking;

    public bool IsActive { get; set; } = true;

    public Company Company { get; set; } = null!;

    public List<BankTransaction> Transactions { get; set; } = [];
}
