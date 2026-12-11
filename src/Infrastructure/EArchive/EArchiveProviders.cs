using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Enums;
using Microsoft.Extensions.Options;

namespace Tasko.Infrastructure.EArchive;

public class TrendyolEArchiveProvider : EArchiveProviderBase
{
    public const string HttpClientName = "EArchive.Trendyol";

    public TrendyolEArchiveProvider(IHttpClientFactory httpClientFactory, IOptions<EArchiveOptions> options)
        : base(httpClientFactory, options)
    {
    }

    public override EArchiveProvider Provider => EArchiveProvider.TrendyolEFaturam;

    protected override string ClientName => HttpClientName;

    protected override EArchiveAccount Account => Options.Trendyol;

    protected override string Url(EArchiveAccount account)
        => $"{account.BaseUrl.TrimEnd('/')}/integration/invoice/sellers/{Uri.EscapeDataString(account.CompanyOrSupplierId)}/earchive";

    protected override void Authorize(HttpRequestMessage request, EArchiveAccount account)
    {
        var token = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes($"{account.ApiKey}:{account.ApiSecret}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", token);
        request.Headers.TryAddWithoutValidation("User-Agent", $"{account.CompanyOrSupplierId} - Tasko");
    }
}

public class QnbEArchiveProvider : EArchiveProviderBase
{
    public const string HttpClientName = "EArchive.Qnb";

    public QnbEArchiveProvider(IHttpClientFactory httpClientFactory, IOptions<EArchiveOptions> options)
        : base(httpClientFactory, options)
    {
    }

    public override EArchiveProvider Provider => EArchiveProvider.Qnb;

    protected override string ClientName => HttpClientName;

    protected override EArchiveAccount Account => Options.Qnb;

    protected override string Url(EArchiveAccount account) => $"{account.BaseUrl.TrimEnd('/')}/api/earchive/invoices";

    protected override void Authorize(HttpRequestMessage request, EArchiveAccount account)
    {
        request.Headers.TryAddWithoutValidation("x-api-key", account.ApiKey);
        request.Headers.TryAddWithoutValidation("User-Agent", "Tasko");
    }
}

public class ParasutEArchiveProvider : EArchiveProviderBase
{
    public const string HttpClientName = "EArchive.Parasut";

    public ParasutEArchiveProvider(IHttpClientFactory httpClientFactory, IOptions<EArchiveOptions> options)
        : base(httpClientFactory, options)
    {
    }

    public override EArchiveProvider Provider => EArchiveProvider.Parasut;

    protected override string ClientName => HttpClientName;

    protected override EArchiveAccount Account => Options.Parasut;

    protected override string Url(EArchiveAccount account)
        => $"{account.BaseUrl.TrimEnd('/')}/v4/{Uri.EscapeDataString(account.CompanyOrSupplierId)}/sales_invoices";

    protected override void Authorize(HttpRequestMessage request, EArchiveAccount account)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", account.ApiKey);
        request.Headers.TryAddWithoutValidation("User-Agent", "Tasko");
    }
}

public abstract class EArchiveProviderBase : IEArchiveInvoiceProvider
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly EArchiveOptions _options;

    protected EArchiveProviderBase(IHttpClientFactory httpClientFactory, IOptions<EArchiveOptions> options)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
    }

    public abstract EArchiveProvider Provider { get; }

    protected EArchiveOptions Options => _options;

    protected abstract string ClientName { get; }

    protected abstract EArchiveAccount Account { get; }

    protected abstract string Url(EArchiveAccount account);

    protected abstract void Authorize(HttpRequestMessage request, EArchiveAccount account);

    public async Task<EArchiveIssueResult> IssueAsync(EArchiveDraft draft, EArchiveConnection? connection, CancellationToken cancellationToken)
    {
        var account = Resolve(connection);
        if (string.IsNullOrWhiteSpace(account.ApiKey))
        {
            if (_options.AllowDemoInvoiceNumbers)
            {
                return new EArchiveIssueResult($"EA-DEMO-{draft.DocumentNo}", null);
            }

            throw new InvalidOperationException("E-arşiv API anahtarı yok. Sağlayıcı anahtarını kaydedin.");
        }

        var payload = new
        {
            ettn = draft.Ettn,
            documentNo = draft.DocumentNo,
            documentType = draft.DocumentType.ToString(),
            documentDate = draft.DocumentDate.ToString("yyyy-MM-dd"),
            customerName = draft.CustomerName,
            total = draft.Total,
            // İade belgesinde bağlı satış faturasının numarası (Sprint 9.2).
            referenceInvoiceNo = draft.ReferenceInvoiceNo,
            receiverTaxNumber = draft.ReceiverTaxNumber,
            // İnternet satışı bilgileri; alan adları sağlayıcının gerçek sözleşmesine göre doğrulanmadı.
            internetSale = draft.InternetSale is { } sale
                ? new
                {
                    webAddress = sale.WebAddress,
                    paymentMethod = sale.PaymentMethod,
                    paymentDate = sale.PaymentDate.ToString("yyyy-MM-dd"),
                    carrierName = sale.CarrierName,
                    carrierTaxNumber = sale.CarrierTaxNumber,
                    despatchDate = sale.DespatchDate.ToString("yyyy-MM-dd"),
                    note = EArchiveInternetSale.Statement
                }
                : null,
            lines = draft.Lines.Select(line => new { name = line.Name, quantity = line.Quantity, unitPrice = line.UnitPrice })
        };
        var body = await SendAsync(account, Url(account), payload, cancellationToken);
        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
        var invoiceNo = Text(document.RootElement, "invoiceNumber", "invoiceNo")
            ?? throw new InvalidOperationException("E-arşiv fatura numarası dönmedi.");
        // PDF adresi alan adı sağlayıcı sözleşmesine göre doğrulanmadı; yalnız https adresi kabul edilir.
        var pdfUrl = Text(document.RootElement, "pdfUrl", "pdfLink", "invoiceUrl");
        return new EArchiveIssueResult(
            invoiceNo,
            pdfUrl is not null && Uri.TryCreate(pdfUrl, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps ? pdfUrl : null);
    }

    private static string? Text(JsonElement root, params string[] names)
    {
        foreach (var name in names)
        {
            if (root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString()))
            {
                return value.GetString()!.Trim();
            }
        }

        return null;
    }

    /// <summary>
    /// Sprint 9.2: faturayı sağlayıcıda iptal eder. Adres, fatura kesme adresinin altında genel bir kalıptır
    /// (<c>{fatura adresi}/{numara}/cancel</c>); sağlayıcının gerçek iptal sözleşmesi doğrulanmadı.
    /// </summary>
    public async Task CancelAsync(EArchiveCancellation cancellation, EArchiveConnection? connection, CancellationToken cancellationToken)
    {
        var account = Resolve(connection);
        if (string.IsNullOrWhiteSpace(account.ApiKey))
        {
            if (_options.AllowDemoInvoiceNumbers && cancellation.InvoiceNo.StartsWith("EA-DEMO-", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            throw new InvalidOperationException("E-arşiv API anahtarı yok. Sağlayıcı anahtarını kaydedin.");
        }

        var url = $"{Url(account)}/{Uri.EscapeDataString(cancellation.InvoiceNo)}/cancel";
        await SendAsync(account, url, new
        {
            invoiceNo = cancellation.InvoiceNo,
            documentNo = cancellation.DocumentNo,
            reason = cancellation.Reason
        }, cancellationToken);
    }

    private EArchiveAccount Resolve(EArchiveConnection? connection) => connection is null
        ? Account
        : new EArchiveAccount
        {
            BaseUrl = string.IsNullOrWhiteSpace(connection.BaseUrl) ? Account.BaseUrl : connection.BaseUrl,
            ApiKey = connection.ApiKey,
            ApiSecret = connection.ApiSecret,
            CompanyOrSupplierId = connection.CompanyOrSupplierId
        };

    private async Task<string> SendAsync(EArchiveAccount account, string url, object payload, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Accept.ParseAdd("application/json");
        Authorize(request, account);
        using var response = await _httpClientFactory.CreateClient(ClientName).SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var detail = body.Length > 240 ? body[..240] : body;
            throw new InvalidOperationException($"E-arşiv yanıtı {(int)response.StatusCode}: {detail}");
        }

        return body;
    }
}
