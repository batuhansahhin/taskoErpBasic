using Tasko.Domain.Enums;

namespace Tasko.Application.Inventory.StockCards.Queries.GetStockCards;

public class StockCardListItemDto
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string Barcode { get; init; } = string.Empty;

    public int? ParentProductId { get; init; }

    public string ParentName { get; init; } = string.Empty;

    public string Color { get; init; } = string.Empty;

    public string Size { get; init; } = string.Empty;

    public bool IsBundle { get; init; }

    public string CategoryCode { get; init; } = string.Empty;

    public string UnitCode { get; init; } = string.Empty;

    public StockCardType CardType { get; init; }

    public bool CanPurchase { get; init; }

    public bool CanSell { get; init; }

    public decimal PurchaseVatRate { get; init; }

    public decimal SalesVatRate { get; init; }

    public decimal OnHand { get; set; }

    public decimal PurchasePrice { get; init; }

    public decimal StorePrice { get; init; }

    public decimal WebPrice { get; init; }

    public decimal DealerPrice { get; init; }
}
