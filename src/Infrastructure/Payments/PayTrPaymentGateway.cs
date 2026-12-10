using System.Globalization;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Tasko.Application.Common.Interfaces;
using FluentValidation.Results;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Infrastructure.Payments;

/// <summary>
/// PayTR iFrame API. 1. adım: sunucudan token alınır, müşteri PayTR ödeme sayfasına gider.
/// 2. adım: PayTR sonucu bildirim adresine imzalı POST eder; sipariş yalnız bu bildirimle onaylanır.
/// Anahtar yoksa ve demo açıksa (geliştirme) ödeme yerel dönüş sayfasından tamamlanır.
/// </summary>
public class PayTrPaymentGateway : ICardPaymentGateway
{
    private readonly PayTrOptions _options;
    private readonly HttpClient _http;
    private readonly ILogger<PayTrPaymentGateway> _logger;

    public PayTrPaymentGateway(IOptions<PayTrOptions> options, HttpClient http, ILogger<PayTrPaymentGateway> logger)
    {
        _options = options.Value;
        _http = http;
        _logger = logger;
    }

    public string ProviderName => "PayTR";

    private bool HasKeys => !string.IsNullOrWhiteSpace(_options.MerchantId)
        && !string.IsNullOrWhiteSpace(_options.MerchantKey)
        && !string.IsNullOrWhiteSpace(_options.MerchantSalt);

    public bool IsDemoMode => _options.AllowDemoPayments && !HasKeys;

    public async Task<CardPaymentSession> StartAsync(CardPaymentRequest request, CancellationToken cancellationToken)
    {
        // 64 haneli onaltılık jeton: PayTR merchant_oid (yalnız harf/rakam, en çok 64) ve dönüş adresindeki anahtar.
        var token = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{request.OrderId}:{request.OrderNumber}:{Guid.NewGuid():N}"))).ToLowerInvariant();
        if (!HasKeys)
        {
            if (!_options.AllowDemoPayments)
            {
                throw Invalid("Kart ödemesi yapılandırılmamış. PayTR MerchantId / MerchantKey / MerchantSalt girin.");
            }

            var demoUrl = $"{request.ReturnUrl}{Separator(request.ReturnUrl)}token={token}&demo=1&orderId={request.OrderId}";
            return new CardPaymentSession(token, demoUrl);
        }

        var baseUrl = _options.StorefrontBaseUrl.TrimEnd('/');
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out _))
        {
            throw Invalid("PayTR için vitrin adresi (PayTR:StorefrontBaseUrl) gerekli.");
        }

        if (string.IsNullOrWhiteSpace(request.Email))
        {
            throw Invalid("Kart ödemesi için e-posta gerekli. Vitrin iletişim e-postasını girin.");
        }

        if (string.IsNullOrWhiteSpace(request.ClientIp))
        {
            throw Invalid("Müşteri IP adresi alınamadı.");
        }

        var returnUrl = $"{baseUrl}{request.ReturnUrl}";
        var fields = BuildTokenFields(request, token, $"{returnUrl}{Separator(returnUrl)}token={token}", $"{returnUrl}{Separator(returnUrl)}token={token}&status=failed");
        using var response = await _http.PostAsync(_options.TokenUrl, new FormUrlEncodedContent(fields), cancellationToken);
        var body = await response.Content.ReadFromJsonAsync<JsonObject>(cancellationToken);
        var status = body?["status"]?.GetValue<string>();
        var providerToken = body?["token"]?.GetValue<string>();
        if (!response.IsSuccessStatusCode || status != "success" || string.IsNullOrWhiteSpace(providerToken))
        {
            var reason = body?["reason"]?.GetValue<string>() ?? $"HTTP {(int)response.StatusCode}";
            _logger.LogWarning("PayTR token isteği reddedildi: {Reason} (sipariş {OrderNumber})", reason, request.OrderNumber);
            throw Invalid($"Kart ödemesi başlatılamadı: {reason}");
        }

        return new CardPaymentSession(token, $"{_options.PaymentPageUrl}{providerToken}");
    }

    /// <summary>PayTR 1. adım alanları; paytr_token sırası dokümandaki gibidir.</summary>
    internal Dictionary<string, string> BuildTokenFields(CardPaymentRequest request, string merchantOid, string okUrl, string failUrl)
    {
        var amount = ToKurus(request.Amount).ToString(CultureInfo.InvariantCulture);
        var basket = Convert.ToBase64String(Encoding.UTF8.GetBytes(BasketJson(request)));
        const string noInstallment = "0";
        const string maxInstallment = "0";
        const string currency = "TL";
        var testMode = _options.TestMode ? "1" : "0";
        var email = request.Email!.Trim();
        var ip = request.ClientIp!.Trim();
        var hashStr = string.Concat(_options.MerchantId, ip, merchantOid, email, amount, basket, noInstallment, maxInstallment, currency, testMode);
        return new Dictionary<string, string>
        {
            ["merchant_id"] = _options.MerchantId,
            ["user_ip"] = ip,
            ["merchant_oid"] = merchantOid,
            ["email"] = email,
            ["payment_amount"] = amount,
            ["paytr_token"] = Sign(hashStr + _options.MerchantSalt),
            ["user_basket"] = basket,
            ["debug_on"] = _options.TestMode ? "1" : "0",
            ["no_installment"] = noInstallment,
            ["max_installment"] = maxInstallment,
            ["user_name"] = Cut(request.CustomerName, 60),
            ["user_address"] = Cut(string.IsNullOrWhiteSpace(request.Address) ? "-" : request.Address, 400),
            ["user_phone"] = Cut(string.IsNullOrWhiteSpace(request.Phone) ? "-" : request.Phone, 20),
            ["merchant_ok_url"] = okUrl,
            ["merchant_fail_url"] = failUrl,
            ["timeout_limit"] = _options.TimeoutMinutes.ToString(CultureInfo.InvariantCulture),
            ["currency"] = currency,
            ["test_mode"] = testMode,
            ["lang"] = "tr"
        };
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

    /// <summary>PayTR 2. adım: hash = base64(HMAC-SHA256(merchant_oid + salt + status + total_amount, merchant_key)).</summary>
    public CardPaymentNotification? VerifyNotification(IReadOnlyDictionary<string, string> fields)
    {
        if (!HasKeys
            || !fields.TryGetValue("merchant_oid", out var oid) || string.IsNullOrEmpty(oid)
            || !fields.TryGetValue("status", out var status) || string.IsNullOrEmpty(status)
            || !fields.TryGetValue("total_amount", out var totalAmount)
            || !fields.TryGetValue("hash", out var hash) || string.IsNullOrEmpty(hash))
        {
            return null;
        }

        var expected = Encoding.ASCII.GetBytes(Sign(string.Concat(oid, _options.MerchantSalt, status, totalAmount)));
        if (!CryptographicOperations.FixedTimeEquals(expected, Encoding.ASCII.GetBytes(hash)))
        {
            _logger.LogWarning("PayTR bildirimi imzası tutmadı (merchant_oid {MerchantOid}).", oid);
            return null;
        }

        fields.TryGetValue("payment_amount", out var paymentAmount);
        long.TryParse(paymentAmount, NumberStyles.None, CultureInfo.InvariantCulture, out var kurus);
        fields.TryGetValue("failed_reason_msg", out var reason);
        return new CardPaymentNotification(oid, status == "success", kurus, string.IsNullOrWhiteSpace(reason) ? null : reason);
    }

    internal string Sign(string message)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_options.MerchantKey));
        return Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(message)));
    }

    public static long ToKurus(decimal amount) => (long)decimal.Round(amount * 100m, 0, MidpointRounding.AwayFromZero);

    private static string BasketJson(CardPaymentRequest request)
    {
        var items = request.Basket is { Count: > 0 }
            ? request.Basket
            : [new CardPaymentBasketItem($"Sipariş {request.OrderNumber}", request.Amount, 1m)];
        var array = new JsonArray();
        foreach (var item in items)
        {
            JsonNode quantity = item.Quantity == decimal.Truncate(item.Quantity)
                ? JsonValue.Create((long)item.Quantity)
                : JsonValue.Create(item.Quantity);
            array.Add(new JsonArray(
                JsonValue.Create(Cut(item.Name, 100)),
                JsonValue.Create(item.UnitPrice.ToString("0.00", CultureInfo.InvariantCulture)),
                quantity));
        }

        return array.ToJsonString();
    }

    private static string Separator(string url) => url.Contains('?', StringComparison.Ordinal) ? "&" : "?";

    private static string Cut(string value, int max)
    {
        var trimmed = value.Trim();
        return trimmed.Length <= max ? trimmed : trimmed[..max];
    }

    private static ValidationException Invalid(string message) => new([new ValidationFailure("PaymentMethod", message)]);
}
