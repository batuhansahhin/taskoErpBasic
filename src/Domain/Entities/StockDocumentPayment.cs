using Tasko.Domain.Enums;

namespace Tasko.Domain.Entities;

public class StockDocumentPayment : BaseEntity
{
    public int StockDocumentId { get; set; }

    public PaymentMethod Method { get; set; }

    public decimal Amount { get; set; }

    /// <summary>Mağaza satışında nakit ödemenin girdiği kasa.</summary>
    public int? CashAccountId { get; set; }

    /// <summary>Mağaza satışında kart ödemenin girdiği banka hesabı.</summary>
    public int? BankAccountId { get; set; }

    public CashAccount? CashAccount { get; set; }

    public BankAccount? BankAccount { get; set; }

    public StockDocument StockDocument { get; set; } = null!;
}
