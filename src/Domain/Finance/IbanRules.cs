namespace Tasko.Domain.Finance;

/// <summary>
/// Türkiye IBAN kuralları: boşluksuz, büyük harf, <c>TR</c> + 24 hane ve ISO 7064 mod-97 kontrolü.
/// </summary>
public static class IbanRules
{
    public const int TurkishIbanLength = 26;

    public static string Normalize(string? iban) =>
        new string((iban ?? string.Empty).Where(ch => !char.IsWhiteSpace(ch)).ToArray()).ToUpperInvariant();

    public static bool IsValid(string? iban)
    {
        var value = Normalize(iban);
        if (value.Length != TurkishIbanLength || !value.StartsWith("TR", StringComparison.Ordinal))
        {
            return false;
        }

        if (!value.Skip(2).All(char.IsDigit))
        {
            return false;
        }

        var rearranged = value[4..] + value[..4];
        var remainder = 0;
        foreach (var ch in rearranged)
        {
            var digits = char.IsDigit(ch) ? ch.ToString() : (ch - 'A' + 10).ToString();
            foreach (var digit in digits)
            {
                remainder = (remainder * 10 + (digit - '0')) % 97;
            }
        }

        return remainder == 1;
    }
}
