using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum EArchiveProvider
{
    TrendyolEFaturam = 1,

    Qnb = 2,

    Parasut = 3
}
