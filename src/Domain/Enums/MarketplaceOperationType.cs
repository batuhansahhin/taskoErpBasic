using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MarketplaceOperationType
{
    OrderPull = 1,

    StockPush = 2,

    ConnectionTest = 3
}
