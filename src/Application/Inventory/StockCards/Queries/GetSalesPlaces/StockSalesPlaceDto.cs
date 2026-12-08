namespace Tasko.Application.Inventory.StockCards.Queries.GetSalesPlaces;

public class StockSalesPlaceDto
{
    public int Id { get; init; }

    public int CustomerId { get; init; }

    public string CustomerCode { get; init; } = string.Empty;

    public string CustomerName { get; init; } = string.Empty;

    public string CustomerStockCode { get; init; } = string.Empty;
}
