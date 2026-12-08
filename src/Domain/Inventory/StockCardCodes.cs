namespace Tasko.Domain.Inventory;

public static class StockCardCodes
{
    public static string Format(string categoryCode, int number)
    {
        if (string.IsNullOrWhiteSpace(categoryCode))
        {
            throw new ArgumentException("Kategori kodu zorunludur.", nameof(categoryCode));
        }

        if (number < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(number), "Kart sırası 1 ile başlar.");
        }

        return $"{categoryCode.Trim()}-{number:0000}";
    }
}
