using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SalesChannelGroup
{
    All = 0,

    // 1 (eski Pos) bilinçli olarak boş bırakılır; mevcut sayısal değerler kaydırılmaz.

    Marketplace = 2,

    B2C = 3,

    B2B = 4,

    /// <summary>Mağaza satış fişi (Sprint 6).</summary>
    Store = 5
}
