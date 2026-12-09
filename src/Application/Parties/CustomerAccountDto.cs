using Tasko.Domain.Enums;

namespace Tasko.Application.Parties;

public class CustomerListItemDto : PartyListItemDto
{
    public decimal CreditLimit { get; init; }
}

public class CustomerDetailDto : PartyCardDetailDto
{
    public decimal CreditLimit { get; init; }

    public RiskLimitAction RiskLimitAction { get; init; } = RiskLimitAction.Warn;

    public bool IsBlacklisted { get; init; }

    public decimal OpenOrderTotal { get; init; }

    public bool IsB2BDealer { get; init; }

    public string? DealerLoginCode { get; init; }

    public bool HasDealerPassword { get; init; }

    public decimal Balance { get; init; }

    public IReadOnlyList<CustomerLedgerItemDto> Entries { get; init; } = [];
}

public class CustomerLedgerItemDto
{
    public int Id { get; init; }

    public CustomerLedgerEntryType EntryType { get; init; }

    public DateOnly TransactionDate { get; init; }

    public decimal Amount { get; init; }

    public PaymentMethod? PaymentMethod { get; init; }

    public string? DocumentNo { get; init; }

    public string? Note { get; init; }
}

public class CustomerBalanceDto
{
    public decimal Balance { get; init; }
}
