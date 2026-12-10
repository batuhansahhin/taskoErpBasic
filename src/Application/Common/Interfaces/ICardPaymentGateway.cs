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

    /// <summary>
    /// Sağlayıcının sunucudan sunucuya bildirimini imzasıyla doğrular. İmza tutmazsa veya alan eksikse <c>null</c> döner.
    /// </summary>
    CardPaymentNotification? VerifyNotification(IReadOnlyDictionary<string, string> fields);
}

public record CardPaymentRequest(
    int OrderId,
    string OrderNumber,
    decimal Amount,
    string CustomerName,
    string? Email,
    string ReturnUrl,
    string? Phone = null,
    string? Address = null,
    string? ClientIp = null,
    IReadOnlyList<CardPaymentBasketItem>? Basket = null);

public record CardPaymentBasketItem(string Name, decimal UnitPrice, decimal Quantity);

public record CardPaymentSession(string Token, string RedirectUrl);

public record CardPaymentCallback(string Token, string Status, string? ProviderReference);

public record CardPaymentResult(bool Success, string? ProviderReference, string? Message);

/// <summary>Doğrulanmış sağlayıcı bildirimi. <paramref name="PaymentAmountKurus"/> ödeme başlatılırken gönderilen tutardır (kuruş).</summary>
public record CardPaymentNotification(string Token, bool Success, long PaymentAmountKurus, string? FailureReason);
