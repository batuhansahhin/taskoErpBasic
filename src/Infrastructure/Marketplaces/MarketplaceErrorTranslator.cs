using System.Text.RegularExpressions;

namespace Tasko.Infrastructure.Marketplaces;

public static class MarketplaceErrorTranslator
{
    public static string SyncSucceeded(int ingested, int stockPushed)
        => $"{ingested} yeni sipariş çekildi, {stockPushed} ürün stoğu güncellendi.";

    public static string Translate(Exception exception)
    {
        if (exception is TimeoutException or TaskCanceledException)
        {
            return TimeoutMessage;
        }

        return Translate(exception.Message);
    }

    public static string Translate(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return "Pazaryeri işlemi tamamlanamadı. Bir süre sonra yeniden deneyin.";
        }

        if (message.Contains("Barkod eşleşmedi", StringComparison.OrdinalIgnoreCase))
        {
            return "Siparişteki barkod hiçbir ürüne eşlenmemiş. Eşleme ekranından barkodu bir stok kartına bağlayın.";
        }

        if (message.Contains("Timeout", StringComparison.OrdinalIgnoreCase)
            || message.Contains("task was canceled", StringComparison.OrdinalIgnoreCase)
            || message.Contains("zaman aş", StringComparison.OrdinalIgnoreCase))
        {
            return TimeoutMessage;
        }

        var status = ReadStatus(message);
        return status switch
        {
            401 => "Kimlik doğrulanamadı. API anahtarını ve gizli anahtarı pazaryeri panelindeki entegrasyon bilgileriyle yeniden girin.",
            403 => "Erişim reddedildi. User-Agent formatını kontrol edin. Trendyol stage ortamında IP yetkisi yoksa istek de reddedilir.",
            404 => "Servis adresi bulunamadı. Satıcı numarasını ve sandbox seçimini kontrol edin.",
            429 => "Pazaryeri istek limiti nedeniyle 10 dakika bekleme moduna alındı",
            >= 500 => "Pazaryeri servisi şu an yanıt vermiyor. Kısa bir süre sonra yeniden deneyin.",
            _ => message.Length > 500 ? message[..500] : message
        };
    }

    private const string TimeoutMessage = "Pazaryeri zamanında yanıt vermedi. Bağlantınızı kontrol edip yeniden deneyin.";

    private static int? ReadStatus(string message)
    {
        var match = Regex.Match(message, @"(?:HTTP|Pazaryeri yanıtı)\s+(\d{3})", RegexOptions.IgnoreCase);
        return match.Success && int.TryParse(match.Groups[1].Value, out var status) ? status : null;
    }
}
