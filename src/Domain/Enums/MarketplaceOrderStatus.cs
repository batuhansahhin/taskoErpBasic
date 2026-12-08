using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MarketplaceOrderStatus
{
    New = 1,

    Packed = 2,

    Shipped = 3,

    Cancelled = 4
}
