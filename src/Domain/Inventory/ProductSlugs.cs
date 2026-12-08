using System.Globalization;
using System.Text;

namespace Tasko.Domain.Inventory;

public static class ProductSlugs
{
    public static string? FromText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var lower = value.Trim().ToLower(new CultureInfo("tr-TR"));
        var builder = new StringBuilder(lower.Length);
        var dash = false;
        foreach (var raw in lower)
        {
            var ch = raw switch
            {
                'ç' => 'c',
                'ğ' => 'g',
                'ı' => 'i',
                'i' => 'i',
                'ö' => 'o',
                'ş' => 's',
                'ü' => 'u',
                _ => raw
            };
            if (ch is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                builder.Append(ch);
                dash = false;
                continue;
            }

            if (!dash && builder.Length > 0)
            {
                builder.Append('-');
                dash = true;
            }
        }

        var slug = builder.ToString().Trim('-');
        if (slug.Length > 150)
        {
            slug = slug[..150].Trim('-');
        }

        return slug.Length == 0 ? null : slug;
    }
}
