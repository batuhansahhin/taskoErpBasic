using Tasko.Domain.Enums;

namespace Tasko.Domain.Entities;

public class StockDocumentPayment : BaseEntity
{
    public int StockDocumentId { get; set; }

    public PaymentMethod Method { get; set; }

    public decimal Amount { get; set; }

    public StockDocument StockDocument { get; set; } = null!;
}
