using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SalesChannel
{
    Store = 1,

    Trendyol = 2,

    Hepsiburada = 3,

    Ciceksepeti = 4,

    B2C = 5,

    B2B = 6
}
