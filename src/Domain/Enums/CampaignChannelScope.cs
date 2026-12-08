using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CampaignChannelScope
{
    B2COnly = 1,

    // 2 (eski PosOnly) bilinçli olarak boş bırakılır: POS kapsam dışı; mevcut sayısal değerler kaydırılmaz.
    All = 3
}
