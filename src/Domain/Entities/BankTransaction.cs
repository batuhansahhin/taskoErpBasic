using Tasko.Domain.Enums;

namespace Tasko.Domain.Entities;

/// <summary>
/// Banka hesap hareketi. Giriş (Opening/IncomingTransfer) pozitif, çıkış (OutgoingTransfer) negatiftir.
/// </summary>
public class BankTransaction : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public int BankAccountId { get; set; }

    public BankTransactionType EntryType { get; set; }

    public DateOnly TransactionDate { get; set; }

    public decimal Amount { get; set; }

    public string? DocumentNo { get; set; }

    public int? CustomerId { get; set; }

    public int? SupplierId { get; set; }

    public int? MarketplaceOrderId { get; set; }

    public string? Note { get; set; }

    public Company Company { get; set; } = null!;

    public BankAccount BankAccount { get; set; } = null!;

    public Customer? Customer { get; set; }

    public Supplier? Supplier { get; set; }

    public MarketplaceOrder? MarketplaceOrder { get; set; }
}
