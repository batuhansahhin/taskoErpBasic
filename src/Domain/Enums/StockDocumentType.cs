using System.Text.Json.Serialization;

namespace ErpLite.Domain.Enums;

/// <summary>
/// Stok fişi sayfaları ayrı tablo değildir. Yeni sayfa bu enum'a bir değer ekler.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum StockDocumentType
{
    ManualEntry = 1
}
