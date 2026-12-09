using System.Text.RegularExpressions;

namespace Tasko.Domain.Finance;

/// <summary>SWIFT/BIC: 4 harf banka, 2 harf ülke, 2 karakter yer, isteğe bağlı 3 karakter şube (8 veya 11).</summary>
public static partial class SwiftRules
{
    public static string Normalize(string? swift) =>
        new string((swift ?? string.Empty).Where(ch => !char.IsWhiteSpace(ch)).ToArray()).ToUpperInvariant();

    public static bool IsValid(string? swift) => Pattern().IsMatch(Normalize(swift));

    [GeneratedRegex("^[A-Z]{6}[A-Z0-9]{2}([A-Z0-9]{3})?$")]
    private static partial Regex Pattern();
}
