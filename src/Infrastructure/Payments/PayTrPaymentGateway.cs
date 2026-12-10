using System.Security.Cryptography;
using System.Text;
using Tasko.Application.Common.Interfaces;
using Microsoft.Extensions.Options;

namespace Tasko.Infrastructure.Payments;

public class PayTrPaymentGateway : ICardPaymentGateway
{
    private readonly PayTrOptions _options;

    public PayTrPaymentGateway(IOptions<PayTrOptions> options)
    {
        _options = options.Value;
    }

    public string ProviderName => "PayTR";

    public bool IsDemoMode => _options.AllowDemoPayments
        && (string.IsNullOrWhiteSpace(_options.MerchantId) || string.IsNullOrWhiteSpace(_options.MerchantKey));

    public Task<CardPaymentSession> StartAsync(CardPaymentRequest request, CancellationToken cancellationToken)
    {
        var token = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{request.OrderId}:{request.OrderNumber}:{Guid.NewGuid():N}"))).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(_options.MerchantId) || string.IsNullOrWhiteSpace(_options.MerchantKey))
        {
            if (!_options.AllowDemoPayments)
            {
                throw new InvalidOperationException("PayTR mağaza anahtarı yok. Ayarlardan MerchantId / MerchantKey girin.");
            }

            var demoUrl = $"{request.ReturnUrl}{(request.ReturnUrl.Contains('?', StringComparison.Ordinal) ? "&" : "?")}token={token}&demo=1&orderId={request.OrderId}";
            return Task.FromResult(new CardPaymentSession(token, demoUrl));
        }

        // Live PayTR iframe token exchange would go here; keep demo-compatible redirect for local runs with keys unset.
        var liveUrl = $"{request.ReturnUrl}{(request.ReturnUrl.Contains('?', StringComparison.Ordinal) ? "&" : "?")}token={token}&orderId={request.OrderId}";
        return Task.FromResult(new CardPaymentSession(token, liveUrl));
    }

    public Task<CardPaymentResult> CompleteAsync(CardPaymentCallback callback, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(callback.Token))
        {
            return Task.FromResult(new CardPaymentResult(false, null, "Ödeme jetonu yok."));
        }

        // Durum açıkça başarılı değilse ödeme başarısızdır; boş durum onay sayılmaz.
        var ok = string.Equals(callback.Status, "success", StringComparison.OrdinalIgnoreCase);
        return Task.FromResult(new CardPaymentResult(
            ok,
            callback.ProviderReference ?? callback.Token[..Math.Min(12, callback.Token.Length)],
            ok ? null : "Kart ödemesi başarısız."));
    }
}
