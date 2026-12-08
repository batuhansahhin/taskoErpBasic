using Tasko.Domain.Enums;

namespace Tasko.Application.Parties;

public class SupplierListItemDto
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public decimal Balance { get; set; }
}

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
