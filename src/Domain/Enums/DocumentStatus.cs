using System.Text.Json.Serialization;

namespace ErpLite.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DocumentStatus
{
    Draft = 0,
    Posted = 1
}
