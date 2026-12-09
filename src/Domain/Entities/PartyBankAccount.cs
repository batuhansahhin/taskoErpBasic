namespace Tasko.Domain.Entities;

public class PartyBankAccount
{
    public string BankName { get; set; } = string.Empty;

    public string? BranchName { get; set; }

    public string Iban { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
}
