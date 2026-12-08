using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PriceKind
{
    Purchase = 1,
    Sales = 2
}
