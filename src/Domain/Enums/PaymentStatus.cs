using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PaymentStatus
{
    None = 0,

    Pending = 1,

    Paid = 2,

    Failed = 3
}
