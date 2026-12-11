using Tasko.Domain.Common;

namespace Tasko.Domain.Entities;

/// <summary>Vitrin siparişlerini taşıyan kargo firması. Firmada en çok bir varsayılan taşıyıcı olur.</summary>
public class Carrier : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Takip linki kalıbı; <c>{kod}</c> yerine kargo takip kodu konur.</summary>
    public string? TrackingUrlTemplate { get; set; }

    /// <summary>E-arşiv internet satışı faturasında taşıyıcının VKN (10 hane) veya TCKN (11 hane) numarası.</summary>
    public string? TaxNumber { get; set; }

    public bool IsActive { get; set; } = true;

    public bool IsDefault { get; set; }

    public const string TrackingCodeToken = "{kod}";

    public string? TrackingUrl(string? trackingCode) =>
        string.IsNullOrWhiteSpace(TrackingUrlTemplate) || string.IsNullOrWhiteSpace(trackingCode)
            ? null
            : TrackingUrlTemplate.Replace(TrackingCodeToken, Uri.EscapeDataString(trackingCode.Trim()), StringComparison.Ordinal);
}
