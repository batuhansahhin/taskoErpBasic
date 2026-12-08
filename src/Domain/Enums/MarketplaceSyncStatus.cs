using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MarketplaceSyncStatus
{
    Queued = 1,

    Synced = 2,

    Failed = 3
}
