using Tasko.Domain.Enums;

namespace Tasko.Application.Parties;

public class SupplierListItemDto : PartyListItemDto;

public class SupplierBalanceDto
{
    public decimal Balance { get; init; }
}

public class SupplierLedgerItemDto
{
    public int Id { get; init; }

    public SupplierLedgerEntryType EntryType { get; init; }

    public DateOnly TransactionDate { get; init; }

    public decimal Amount { get; init; }

    public PaymentMethod? PaymentMethod { get; init; }

    public string? DocumentNo { get; init; }

    public string? Note { get; init; }
}
