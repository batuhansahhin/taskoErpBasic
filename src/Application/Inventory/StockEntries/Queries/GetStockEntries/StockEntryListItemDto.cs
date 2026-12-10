using Tasko.Domain.Enums;

namespace Tasko.Application.Inventory.StockEntries.Queries.GetStockEntries;

public class StockEntryListItemDto
{
    public int Id { get; init; }

    public string DocumentNo { get; init; } = string.Empty;

    public DateOnly DocumentDate { get; init; }

    public string WarehouseName { get; init; } = string.Empty;

    public DocumentStatus Status { get; init; }

    public decimal TotalQuantity { get; init; }

    /// <summary>Stoku artıran satırların miktarı (sayımda fazla çıkan).</summary>
    public decimal InQuantity { get; init; }

    /// <summary>Stoku azaltan satırların miktarı (sayımda eksik çıkan).</summary>
    public decimal OutQuantity { get; init; }

    public decimal PostedStockQuantity { get; init; }
}
