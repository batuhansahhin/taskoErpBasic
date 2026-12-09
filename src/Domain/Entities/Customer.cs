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

    public bool IsB2BDealer { get; set; }

    public string? DealerLoginCode { get; set; }

    public string? DealerPasswordHash { get; set; }
}
