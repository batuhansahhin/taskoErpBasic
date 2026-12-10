namespace Tasko.Infrastructure.Payments;

public class PayTrOptions
{
    public const string SectionName = "PayTR";

    public string MerchantId { get; set; } = string.Empty;

    public string MerchantKey { get; set; } = string.Empty;

    public string MerchantSalt { get; set; } = string.Empty;

    /// <summary>
    /// When true (Development default), missing merchant credentials complete card payments locally.
    /// </summary>
    public bool AllowDemoPayments { get; set; }

    /// <summary>
    /// PayTR test işlemi (test_mode=1). Varsayılan açık: canlı tahsilat için yalnız bilerek kapatılır.
    /// </summary>
    public bool TestMode { get; set; } = true;

    /// <summary>Vitrinin dışarıdan erişilen adresi (ör. https://magaza.ornek.com); başarılı/başarısız dönüş adresi bundan kurulur.</summary>
    public string StorefrontBaseUrl { get; set; } = string.Empty;

    public string TokenUrl { get; set; } = "https://www.paytr.com/odeme/api/get-token";

    public string PaymentPageUrl { get; set; } = "https://www.paytr.com/odeme/guvenli/";

    /// <summary>
    /// PayTR ödeme sayfası süresi (dakika). Yerel 30 dakikalık zaman aşımı işinden kısa tutulur; böylece PayTR
    /// ödemeyi kapatmadan sipariş iptal edilmez.
    /// </summary>
    public int TimeoutMinutes { get; set; } = 20;
}
