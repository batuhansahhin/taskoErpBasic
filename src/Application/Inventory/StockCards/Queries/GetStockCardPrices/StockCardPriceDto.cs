using Tasko.Domain.Enums;

namespace Tasko.Application.Inventory.StockCards.Queries.GetStockCardPrices;

public class StockCardPriceDto
{
    public int Id { get; init; }

    public PriceKind Kind { get; init; }

    public string CurrencyCode { get; init; } = string.Empty;

    public decimal Amount { get; init; }

    public DateOnly ValidFrom { get; init; }

    public int? SupplierId { get; init; }

    public string SupplierName { get; init; } = string.Empty;

    public int? CustomerId { get; init; }

    public string CustomerName { get; init; } = string.Empty;
}
