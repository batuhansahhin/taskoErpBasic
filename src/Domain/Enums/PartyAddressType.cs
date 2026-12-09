using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PartyAddressType
{
    Invoice = 1,

    Delivery = 2
}
