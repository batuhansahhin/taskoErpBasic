using Tasko.Domain.Enums;

namespace Tasko.Domain.Entities;

public class Customer : PartyCard
{
    public const string DefaultAccountCategory = "120.01";

    public Customer()
    {
        AccountCategory = DefaultAccountCategory;
    }

    public decimal CreditLimit { get; set; }

    public RiskLimitAction RiskLimitAction { get; set; } = RiskLimitAction.Warn;

    public bool IsBlacklisted { get; set; }
}
