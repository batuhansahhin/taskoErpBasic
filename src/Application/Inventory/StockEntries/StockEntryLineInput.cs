namespace Tasko.Application.Inventory.StockEntries;

public record StockEntryLineInput
{
    public int StockCardId { get; init; }

    public decimal Quantity { get; init; }

    public decimal UnitCost { get; init; }

    public string? Note { get; init; }
}
