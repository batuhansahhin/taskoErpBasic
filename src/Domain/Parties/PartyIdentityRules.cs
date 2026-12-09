namespace Tasko.Domain.Parties;

/// <summary>VKN, TCKN ve IBAN biçim + kontrol hanesi kuralları.</summary>
public static class PartyIdentityRules
{
    public static bool IsValidVkn(string? value)
    {
        if (value is null || value.Length != 10 || !value.All(char.IsAsciiDigit))
        {
            return false;
        }

        var sum = 0;
        for (var i = 0; i < 9; i++)
        {
            var tmp = (value[i] - '0' + (9 - i)) % 10;
            var weighted = tmp * (1 << (9 - i)) % 9;
            if (tmp != 0 && weighted == 0)
            {
                weighted = 9;
            }

            sum += weighted;
        }

        return (10 - sum % 10) % 10 == value[9] - '0';
    }

    public static bool IsValidTckn(string? value)
    {
        if (value is null || value.Length != 11 || !value.All(char.IsAsciiDigit) || value[0] == '0')
        {
            return false;
        }

        var d = value.Select(c => c - '0').ToArray();
        var odd = d[0] + d[2] + d[4] + d[6] + d[8];
        var even = d[1] + d[3] + d[5] + d[7];
        var tenth = ((odd * 7 - even) % 10 + 10) % 10;
        if (tenth != d[9])
        {
            return false;
        }

        return d.Take(10).Sum() % 10 == d[10];
    }

    /// <summary>Türkiye IBAN'ı: TR + 24 hane, mod-97 = 1. Boşluklar yok sayılır.</summary>
    public static bool IsValidIban(string? value)
    {
        var iban = NormalizeIban(value);
        if (iban.Length != 26 || !iban.StartsWith("TR", StringComparison.Ordinal) || !iban[2..].All(char.IsAsciiDigit))
        {
            return false;
        }

        var rearranged = iban[4..] + "2927" + iban[2..4];
        var remainder = 0;
        foreach (var c in rearranged)
        {
            remainder = (remainder * 10 + (c - '0')) % 97;
        }

        return remainder == 1;
    }

    public static string NormalizeIban(string? value) =>
        string.Concat((value ?? string.Empty).Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();
}
