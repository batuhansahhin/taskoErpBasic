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

    public async Task<string> IssueAsync(EArchiveDraft draft, EArchiveConnection? connection, CancellationToken cancellationToken)
    {
        var account = connection is null
            ? Account
            : new EArchiveAccount
            {
                BaseUrl = string.IsNullOrWhiteSpace(connection.BaseUrl) ? Account.BaseUrl : connection.BaseUrl,
                ApiKey = connection.ApiKey,
                ApiSecret = connection.ApiSecret,
                CompanyOrSupplierId = connection.CompanyOrSupplierId
            };
        if (string.IsNullOrWhiteSpace(account.ApiKey))
        {
            if (_options.AllowDemoInvoiceNumbers)
            {
                return $"EA-DEMO-{draft.DocumentNo}";
            }

            throw new InvalidOperationException("E-arşiv API anahtarı yok. Sağlayıcı anahtarını kaydedin.");
        }

        var payload = new
        {
            documentNo = draft.DocumentNo,
            documentType = draft.DocumentType.ToString(),
            documentDate = draft.DocumentDate.ToString("yyyy-MM-dd"),
            customerName = draft.CustomerName,
            total = draft.Total,
            lines = draft.Lines.Select(line => new { name = line.Name, quantity = line.Quantity, unitPrice = line.UnitPrice })
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, Url(account))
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

        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
        foreach (var name in new[] { "invoiceNumber", "invoiceNo", "ettn" })
        {
            if (document.RootElement.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
            {
                var number = value.GetString();
                if (!string.IsNullOrWhiteSpace(number))
                {
                    return number.Trim();
                }
            }
        }

        throw new InvalidOperationException("E-arşiv fatura numarası dönmedi.");
    }
}
