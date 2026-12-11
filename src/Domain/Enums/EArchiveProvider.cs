using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum EArchiveProvider
{
    TrendyolEFaturam = 1,

    Qnb = 2,

    Parasut = 3,

    /// <summary>Fatura entegratör portalında kesilir; Tasko'ya fatura no ve PDF yüklenir.</summary>
    Manual = 4
}
