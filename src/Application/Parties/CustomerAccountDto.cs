using Tasko.Domain.Enums;

namespace Tasko.Application.Parties;

public class CustomerListItemDto
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string? Phone { get; init; }

    public decimal CreditLimit { get; init; }

    public bool IsActive { get; init; }

    public decimal Balance { get; set; }
}

public class CustomerDetailDto
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string? Phone { get; init; }

    public decimal CreditLimit { get; init; }

    public string? Note { get; init; }

    public bool IsB2BDealer { get; init; }

    public string? DealerLoginCode { get; init; }

    public bool HasDealerPassword { get; init; }

    public bool IsActive { get; init; }

    public bool CodeLocked { get; init; }

    public PartyKind PartyKind { get; init; }

    public string? InvoiceCity { get; init; }

    public string? InvoiceDistrict { get; init; }

    public string? InvoiceAddress { get; init; }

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
