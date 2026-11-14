using ErpLite.Domain.Enums;

namespace ErpLite.Application.Inventory.StockEntries.Queries.GetStockEntries;

public class StockEntryListItemDto
{
    public int Id { get; init; }

    public string DocumentNo { get; init; } = string.Empty;

    public DateOnly DocumentDate { get; init; }

    public string WarehouseName { get; init; } = string.Empty;

    public DocumentStatus Status { get; init; }

    public decimal TotalQuantity { get; init; }

    public decimal PostedStockQuantity { get; init; }

    public int CurrentAccountEntryCount { get; init; }
}
