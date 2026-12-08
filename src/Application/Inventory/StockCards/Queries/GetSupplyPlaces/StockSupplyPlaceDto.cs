namespace Tasko.Application.Inventory.StockCards.Queries.GetSupplyPlaces;

public class StockSupplyPlaceDto
{
    public int Id { get; init; }

    public int SupplierId { get; init; }

    public string SupplierCode { get; init; } = string.Empty;

    public string SupplierName { get; init; } = string.Empty;

    public string SupplierStockCode { get; init; } = string.Empty;
}
