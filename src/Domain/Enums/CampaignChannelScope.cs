using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CampaignChannelScope
{
    B2COnly = 1,
    PosOnly = 2,
    All = 3
}
