using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

/// <summary>
/// Stok fişi sayfaları ayrı tablo değildir. Yeni sayfa bu enum'a bir değer ekler.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum StockDocumentType
{
    ManualEntry = 1,

    // 2 (eski PosSale) bilinçli olarak boş bırakılır; mevcut sayısal değerler kaydırılmaz.

    ReturnIn = 3,

    WasteOut = 4,

    CountDiff = 5,

    MarketplaceSale = 6,

    B2BSale = 7,

    OpeningEntry = 8,

    Transfer = 9,

    ManualOut = 10,

    InternalConsumption = 11,

    OtherIn = 12,

    OtherOut = 13,

    /// <summary>Mağaza satış fişi: stok ve hizmet satırları, nakit / kart / veresiye ödeme.</summary>
    StoreSale = 14
}
