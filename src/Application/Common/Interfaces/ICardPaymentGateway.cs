namespace Tasko.Application.Common.Interfaces;

public interface ICardPaymentGateway
{
    string ProviderName { get; }

    /// <summary>
    /// Sağlayıcı anahtarı yok ve demo ödeme açık (yalnız geliştirme). Yalnız bu modda ödeme sonucu tarayıcıdan
    /// tamamlanabilir; gerçek modda ödeme yalnız sağlayıcının imzalı bildirimiyle onaylanır.
    /// </summary>
    bool IsDemoMode { get; }

    Task<CardPaymentSession> StartAsync(CardPaymentRequest request, CancellationToken cancellationToken);

    Task<CardPaymentResult> CompleteAsync(CardPaymentCallback callback, CancellationToken cancellationToken);
}

public record CardPaymentRequest(
    int OrderId,
    string OrderNumber,
    decimal Amount,
    string CustomerName,
    string? Email,
    string ReturnUrl);

public record CardPaymentSession(string Token, string RedirectUrl);

public record CardPaymentCallback(string Token, string Status, string? ProviderReference);

public record CardPaymentResult(bool Success, string? ProviderReference, string? Message);
