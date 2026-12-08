using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DocumentStatus
{
    Draft = 0,
    Posted = 1
}
