using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PartyContactType
{
    Mobile = 1,

    Phone = 2,

    Email = 3
}
