using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Microsoft.Extensions.Options;

namespace Tasko.Infrastructure.Marketplaces;

public class HepsiburadaMarketplaceProvider : IMarketplaceProvider
{
    public const string HttpClientName = "Hepsiburada";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly MarketplaceEndpointOptions _endpoints;
    private readonly ISecretProtector _secrets;

    public HepsiburadaMarketplaceProvider(
        IHttpClientFactory httpClientFactory,
        IOptions<MarketplaceEndpointOptions> endpoints,
        ISecretProtector secrets)
    {
        _secrets = secrets;
        _httpClientFactory = httpClientFactory;
        _endpoints = endpoints.Value;
    }

    public SalesChannel Channel => SalesChannel.Hepsiburada;

    public Task<MarketplaceConnectionResult> TestConnectionAsync(MarketplaceCredential credential, CancellationToken cancellationToken)
    {
        var url = $"{OmsRoot(credential)}/orders/merchantid/{Uri.EscapeDataString(credential.SupplierOrMerchantId)}?offset=0&limit=1";
        return ProbeAsync(credential, url, cancellationToken);
    }

    public async Task<IReadOnlyList<MarketplacePulledOrder>> PullOrdersAsync(MarketplaceCredential credential, DateTimeOffset since, CancellationToken cancellationToken)
    {
        var client = Client();
        var orders = new List<MarketplacePulledOrder>();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        for (var page = 0; page < 20; page++)
        {
            var offset = page * 50;
            var begin = since.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var end = DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var url = $"{OmsRoot(credential)}/orders/merchantid/{Uri.EscapeDataString(credential.SupplierOrMerchantId)}?offset={offset.ToString(CultureInfo.InvariantCulture)}&limit=50&begindate={begin}&enddate={end}";
            using var request = Authorized(HttpMethod.Get, url, credential);
            using var response = await client.SendAsync(request, cancellationToken);
            var body = await MarketplaceHttp.RequireOkAsync(response, cancellationToken);
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "[]" : body);
            var packages = MarketplaceJson.Items(document.RootElement, "items", "data", "orders").ToList();
            foreach (var package in packages)
            {
                var mapped = MapPackage(package, today);
                if (mapped is not null)
                {
                    orders.Add(mapped);
                }
            }

            var total = MarketplaceJson.Integer(document.RootElement, packages.Count, "totalCount", "totalElements");
            if (packages.Count == 0 || offset + packages.Count >= total)
            {
                break;
            }
        }

        return orders;
    }

    public async Task PushStockAsync(MarketplaceCredential credential, IReadOnlyList<MarketplaceStockPush> items, CancellationToken cancellationToken)
    {
        var payload = items
            .Select(item => new
            {
                merchantSku = string.IsNullOrWhiteSpace(item.Sku) ? item.Barcode : item.Sku,
                availableStock = item.Quantity
            })
            .ToList();
        if (payload.Count == 0)
        {
            return;
        }

        var url = $"{ListingRoot(credential)}/listings/merchantid/{Uri.EscapeDataString(credential.SupplierOrMerchantId)}/stock-uploads";
        using var request = Authorized(HttpMethod.Post, url, credential);
        request.Content = JsonContent.Create(payload, options: MarketplaceJson.Options);
        using var response = await Client().SendAsync(request, cancellationToken);
        await MarketplaceHttp.RequireOkAsync(response, cancellationToken);
    }

    private async Task<MarketplaceConnectionResult> ProbeAsync(MarketplaceCredential credential, string url, CancellationToken cancellationToken)
    {
        using var request = Authorized(HttpMethod.Get, url, credential);
        using var response = await Client().SendAsync(request, cancellationToken);
        var body = await MarketplaceHttp.ReadAsync(response, cancellationToken);
        return response.IsSuccessStatusCode
            ? new MarketplaceConnectionResult(true, "Hepsiburada bağlantısı kuruldu.")
            : new MarketplaceConnectionResult(false, MarketplaceHttp.Describe(response.StatusCode, body));
    }

    private static MarketplacePulledOrder? MapPackage(JsonElement package, DateOnly fallbackDate)
    {
        var status = MarketplaceStatusMap.Map(MarketplaceJson.Text(package, "status", "packageStatus"));
        if (status is null)
        {
            return MarketplaceOrderFromOpenPackage(package, fallbackDate);
        }

        return Map(package, status.Value, fallbackDate);
    }

    private static MarketplacePulledOrder? MarketplaceOrderFromOpenPackage(JsonElement package, DateOnly fallbackDate)
    {
        if (MarketplaceJson.Text(package, "status", "packageStatus").Length > 0)
        {
            return null;
        }

        return Map(package, MarketplaceOrderStatus.New, fallbackDate);
    }

    private static MarketplacePulledOrder? Map(JsonElement package, MarketplaceOrderStatus status, DateOnly fallbackDate)
    {
        var address = MarketplaceJson.Child(package, "shippingAddress", "deliveryAddress", "invoice");
        var lines = MarketplaceJson.Items(package, "items", "lines")
            .Select(line => new MarketplacePulledLine(
                MarketplaceJson.Text(line, "productBarcode", "barcode", "merchantSku", "hbSku"),
                MarketplaceJson.Number(line, "quantity")))
            .Where(line => line.ExternalBarcode.Length > 0 && line.Quantity > 0)
            .ToList();
        if (lines.Count == 0)
        {
            return null;
        }

        var customer = MarketplaceJson.Text(package, "customerName");
        if (customer.Length == 0 && address is not null)
        {
            customer = MarketplaceJson.Text(address.Value, "name", "recipientName");
        }

        return new MarketplacePulledOrder(
            MarketplaceJson.Text(package, "orderNumber", "id"),
            MarketplaceJson.Date(package, fallbackDate, "orderDate"),
            customer.Length == 0 ? "Pazaryeri Müşterisi" : customer,
            address is null ? Blank(MarketplaceJson.Text(package, "city")) : Blank(MarketplaceJson.Text(address.Value, "city")),
            address is null ? Blank(MarketplaceJson.Text(package, "town", "district")) : Blank(MarketplaceJson.Text(address.Value, "town", "district")),
            Blank(MarketplaceJson.Text(package, "barcode", "cargoTrackingNumber", "trackingNumber")),
            status,
            lines);
    }

    private HttpClient Client() => _httpClientFactory.CreateClient(HttpClientName);

    private HttpRequestMessage Authorized(HttpMethod method, string url, MarketplaceCredential credential)
    {
        var request = MarketplaceHttp.Request(method, url);
        MarketplaceHttp.Basic(request, credential.SupplierOrMerchantId, _secrets.Unprotect(string.IsNullOrWhiteSpace(credential.ApiSecret) ? credential.ApiKey : credential.ApiSecret));
        MarketplaceHttp.UserAgent(request, $"{credential.SupplierOrMerchantId}_dev");
        return request;
    }

    private string OmsRoot(MarketplaceCredential credential)
        => credential.IsSandbox
            ? MarketplaceEndpoints.Or(_endpoints.HepsiburadaSandboxBaseUrl, "https://oms-external-sit.hepsiburada.com")
            : "https://oms-external.hepsiburada.com";

    private string ListingRoot(MarketplaceCredential credential)
        => credential.IsSandbox
            ? MarketplaceEndpoints.Or(_endpoints.HepsiburadaSandboxBaseUrl, "https://listing-external-sit.hepsiburada.com")
            : "https://listing-external.hepsiburada.com";

    private static string? Blank(string value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
