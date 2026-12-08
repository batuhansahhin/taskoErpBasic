namespace Tasko.Application.Sales.Marketplace;

public static class MarketplaceSecrets
{
    public static string Mask(string? secret)
    {
        if (string.IsNullOrEmpty(secret))
        {
            return string.Empty;
        }

        if (secret.Length <= 4)
        {
            return new string('•', secret.Length);
        }

        return new string('•', secret.Length - 4) + secret[^4..];
    }

    /// <summary>Gelen değer boş veya kayıtlı düz değerin maskesi ise değişiklik yoktur.</summary>
    public static bool Unchanged(string? incoming, string storedPlaintext)
    {
        if (string.IsNullOrWhiteSpace(incoming))
        {
            return true;
        }

        var value = incoming.Trim();
        if (value.All(character => character is '•' or '*' or '·'))
        {
            return true;
        }

        return value == Mask(storedPlaintext);
    }
}
