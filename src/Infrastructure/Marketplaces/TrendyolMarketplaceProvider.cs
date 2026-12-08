using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Microsoft.Extensions.Options;

namespace Tasko.Infrastructure.Marketplaces;

public class TrendyolMarketplaceProvider : IMarketplaceProvider
{
    public const string HttpClientName = "Trendyol";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly MarketplaceEndpointOptions _endpoints;
    private readonly ISecretProtector _secrets;

    public TrendyolMarketplaceProvider(
        IHttpClientFactory httpClientFactory,
        IOptions<MarketplaceEndpointOptions> endpoints,
        ISecretProtector secrets)
    {
        _secrets = secrets;
        _httpClientFactory = httpClientFactory;
        _endpoints = endpoints.Value;
    }

    public SalesChannel Channel => SalesChannel.Trendyol;

    public Task<MarketplaceConnectionResult> TestConnectionAsync(MarketplaceCredential credential, CancellationToken cancellationToken)
    {
        var end = DateTimeOffset.UtcNow;
        var url = OrdersUrl(credential, end.AddHours(-1), end, 0);
        return ProbeAsync(credential, url, cancellationToken);
    }

    public async Task<IReadOnlyList<MarketplacePulledOrder>> PullOrdersAsync(MarketplaceCredential credential, DateTimeOffset since, CancellationToken cancellationToken)
    {
        var end = DateTimeOffset.UtcNow;
        var start = since < end.AddDays(-14) ? end.AddDays(-14) : since;
        var client = Client();
        var orders = new List<MarketplacePulledOrder>();
        for (var page = 0; page < 20; page++)
        {
            using var request = Authorized(HttpMethod.Get, OrdersUrl(credential, start, end, page), credential);
            using var response = await client.SendAsync(request, cancellationToken);
            var body = await MarketplaceHttp.RequireOkAsync(response, cancellationToken);
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
            var content = MarketplaceJson.Items(document.RootElement, "content").ToList();
            foreach (var package in content)
            {
                var mapped = MapPackage(package, DateOnly.FromDateTime(end.UtcDateTime));
                if (mapped is not null)
                {
                    orders.Add(mapped);
                }
            }

            var totalPages = MarketplaceJson.Integer(document.RootElement, page + 1, "totalPages");
            if (content.Count == 0 || page + 1 >= totalPages)
            {
                break;
            }
        }

        return orders;
    }

    public async Task PushStockAsync(MarketplaceCredential credential, IReadOnlyList<MarketplaceStockPush> items, CancellationToken cancellationToken)
    {
        var payload = items
            .Where(item => item.SalePrice is > 0)
            .Select(item => new
            {
                barcode = item.Barcode,
                quantity = item.Quantity,
                salePrice = item.SalePrice,
                listPrice = item.SalePrice
            })
            .ToList();
        if (payload.Count == 0)
        {
            return;
        }

        var url = $"{Root(credential)}/integration/inventory/sellers/{Uri.EscapeDataString(credential.SupplierOrMerchantId)}/products/price-and-inventory";
        using var request = Authorized(HttpMethod.Post, url, credential);
        request.Content = JsonContent.Create(new { items = payload }, options: MarketplaceJson.Options);
        using var response = await Client().SendAsync(request, cancellationToken);
        await MarketplaceHttp.RequireOkAsync(response, cancellationToken);
    }

    private async Task<MarketplaceConnectionResult> ProbeAsync(MarketplaceCredential credential, string url, CancellationToken cancellationToken)
    {
        using var request = Authorized(HttpMethod.Get, url, credential);
        using var response = await Client().SendAsync(request, cancellationToken);
        var body = await MarketplaceHttp.ReadAsync(response, cancellationToken);
        return response.IsSuccessStatusCode
            ? new MarketplaceConnectionResult(true, "Trendyol bağlantısı kuruldu.")
            : new MarketplaceConnectionResult(false, MarketplaceHttp.Describe(response.StatusCode, body));
    }

    private static MarketplacePulledOrder? MapPackage(JsonElement package, DateOnly fallbackDate)
    {
        var status = MarketplaceStatusMap.Map(MarketplaceJson.Text(package, "status", "shipmentPackageStatus"));
        if (status is null)
        {
            return null;
        }

        var address = MarketplaceJson.Child(package, "shipmentAddress", "invoiceAddress");
        var customer = address is null
            ? MarketplaceJson.Text(package, "customerFirstName", "customerName")
            : string.Join(' ', new[]
            {
                MarketplaceJson.Text(address.Value, "firstName", "fullName"),
                MarketplaceJson.Text(address.Value, "lastName")
            }.Where(part => part.Length > 0));
        var lines = MarketplaceJson.Items(package, "lines")
            .Select(line => new MarketplacePulledLine(
                MarketplaceJson.Text(line, "barcode", "merchantSku", "sku"),
                MarketplaceJson.Number(line, "quantity")))
            .Where(line => line.ExternalBarcode.Length > 0 && line.Quantity > 0)
            .ToList();
        if (lines.Count == 0)
        {
            return null;
        }

        var orderNumber = MarketplaceJson.Text(package, "orderNumber", "shipmentPackageId", "id");
        return new MarketplacePulledOrder(
            orderNumber,
            MarketplaceJson.Date(package, fallbackDate, "orderDate"),
            string.IsNullOrWhiteSpace(customer) ? "Pazaryeri Müşterisi" : customer,
            address is null ? null : Blank(MarketplaceJson.Text(address.Value, "city")),
            address is null ? null : Blank(MarketplaceJson.Text(address.Value, "district")),
            Blank(MarketplaceJson.Text(package, "cargoTrackingNumber", "cargoSenderNumber")),
            status.Value,
            lines);
    }

    private HttpClient Client() => _httpClientFactory.CreateClient(HttpClientName);

    private HttpRequestMessage Authorized(HttpMethod method, string url, MarketplaceCredential credential)
    {
        var request = MarketplaceHttp.Request(method, url);
        MarketplaceHttp.Basic(request, _secrets.Unprotect(credential.ApiKey), _secrets.Unprotect(credential.ApiSecret));
        MarketplaceHttp.UserAgent(request, $"{credential.SupplierOrMerchantId} - SelfIntegration");
        return request;
    }

    private string OrdersUrl(MarketplaceCredential credential, DateTimeOffset start, DateTimeOffset end, int page)
    {
        var startMs = start.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
        var endMs = end.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
        return $"{Root(credential)}/integration/order/sellers/{Uri.EscapeDataString(credential.SupplierOrMerchantId)}/orders?startDate={startMs}&endDate={endMs}&page={page.ToString(CultureInfo.InvariantCulture)}&size=50&orderByField=PackageLastModifiedDate&orderByDirection=DESC";
    }

    private string Root(MarketplaceCredential credential)
        => credential.IsSandbox
            ? MarketplaceEndpoints.Or(_endpoints.TrendyolSandboxBaseUrl, "https://stageapigw.trendyol.com")
            : "https://apigw.trendyol.com";

    private static string? Blank(string value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
