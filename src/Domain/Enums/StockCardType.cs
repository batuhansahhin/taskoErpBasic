using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum StockCardType
{
    Commercial = 1,
    RawMaterial = 2,
    SemiFinished = 3,
    Finished = 4,
    Service = 5
}
