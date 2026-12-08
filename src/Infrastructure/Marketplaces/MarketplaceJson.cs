using System.Globalization;
using System.Text.Json;
using Tasko.Domain.Enums;

namespace Tasko.Infrastructure.Marketplaces;

internal static class MarketplaceJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static string Text(JsonElement element, params string[] names)
    {
        foreach (var name in names)
        {
            if (!element.TryGetProperty(name, out var value))
            {
                continue;
            }

            var text = value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Number => value.GetRawText(),
                _ => null
            };
            if (!string.IsNullOrWhiteSpace(text))
            {
                return text.Trim();
            }
        }

        return string.Empty;
    }

    public static decimal Number(JsonElement element, params string[] names)
    {
        foreach (var name in names)
        {
            if (!element.TryGetProperty(name, out var value))
            {
                continue;
            }

            if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number))
            {
                return number;
            }

            if (value.ValueKind == JsonValueKind.String
                && decimal.TryParse(value.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
            {
                return parsed;
            }
        }

        return 0;
    }

    public static DateOnly Date(JsonElement element, DateOnly fallback, params string[] names)
    {
        foreach (var name in names)
        {
            if (!element.TryGetProperty(name, out var value))
            {
                continue;
            }

            if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var epoch))
            {
                var milliseconds = epoch > 9_999_999_999 ? epoch : epoch * 1000;
                return DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).UtcDateTime);
            }

            if (value.ValueKind == JsonValueKind.String
                && DateTime.TryParse(value.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed))
            {
                return DateOnly.FromDateTime(parsed);
            }
        }

        return fallback;
    }

    public static JsonElement? Child(JsonElement element, params string[] names)
    {
        foreach (var name in names)
        {
            if (element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Object)
            {
                return value;
            }
        }

        return null;
    }

    public static IEnumerable<JsonElement> Items(JsonElement element, params string[] names)
    {
        foreach (var name in names)
        {
            if (element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array)
            {
                return value.EnumerateArray().ToArray();
            }
        }

        return element.ValueKind == JsonValueKind.Array ? element.EnumerateArray().ToArray() : [];
    }

    public static int Integer(JsonElement element, int fallback, params string[] names)
    {
        foreach (var name in names)
        {
            if (element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number))
            {
                return number;
            }
        }

        return fallback;
    }
}

internal static class MarketplaceStatusMap
{
    public static MarketplaceOrderStatus? Map(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return null;
        }

        var value = status.Trim().ToLower(new CultureInfo("tr-TR"));
        return value switch
        {
            "created" or "new" or "yeni" or "open" => MarketplaceOrderStatus.New,
            "picking" or "invoiced" or "packed" or "packaged" or "hazırlanıyor" => MarketplaceOrderStatus.Packed,
            "shipped" or "delivered" or "intransit" or "atcollectionpoint" or "undelivered" or "kargoya verildi" or "teslim edildi" => MarketplaceOrderStatus.Shipped,
            "cancelled" or "canceled" or "unpacked" or "unsupplied" or "iptal" or "iptal edildi" => MarketplaceOrderStatus.Cancelled,
            _ => null
        };
    }
}
