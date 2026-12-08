namespace Tasko.Domain.Parties;

public static class PartyCodes
{
    public static string Format(int number)
    {
        if (number < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(number), "Kart sırası 1 ile başlar.");
        }

        return number.ToString("0000000000");
    }
}
