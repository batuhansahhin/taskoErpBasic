using Tasko.Domain.Enums;

namespace Tasko.Application.Inventory.StockCards.Queries.GetStockCardForm;

public class StockCardFormDto
{
    public IReadOnlyList<StockCategoryOptionDto> Categories { get; init; } = [];
}

public class StockCategoryOptionDto
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string Title { get; init; } = string.Empty;

    public StockCardType CardType { get; init; }

    public string UnitCode { get; init; } = string.Empty;

    public bool CanPurchase { get; init; }

    public bool CanSell { get; init; }

    public decimal PurchaseVatRate { get; init; }

    public decimal SalesVatRate { get; init; }

    public decimal DefaultVatRate { get; init; }

    public decimal DefaultPackagingCost { get; init; }

    public decimal DefaultCommissionRate { get; init; }

    public string NextCode { get; init; } = string.Empty;
}
