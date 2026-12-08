namespace Tasko.Domain.Inventory;

public static class StockPriceCurrencies
{
    public static readonly string[] Codes = ["TRY", "USD", "EUR"];

    public static bool IsKnown(string? code)
    {
        return Codes.Contains(code?.Trim(), StringComparer.OrdinalIgnoreCase);
    }
}
