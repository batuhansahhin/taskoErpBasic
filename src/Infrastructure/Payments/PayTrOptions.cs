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
}
