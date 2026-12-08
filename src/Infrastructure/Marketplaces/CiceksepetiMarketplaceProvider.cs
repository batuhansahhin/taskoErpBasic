using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Microsoft.Extensions.Options;

namespace Tasko.Infrastructure.Marketplaces;

public class CiceksepetiMarketplaceProvider : IMarketplaceProvider
{
    public const string HttpClientName = "Ciceksepeti";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly MarketplaceEndpointOptions _endpoints;
    private readonly ISecretProtector _secrets;

    public CiceksepetiMarketplaceProvider(
        IHttpClientFactory httpClientFactory,
        IOptions<MarketplaceEndpointOptions> endpoints,
        ISecretProtector secrets)
    {
        _secrets = secrets;
        _httpClientFactory = httpClientFactory;
        _endpoints = endpoints.Value;
    }

    public SalesChannel Channel => SalesChannel.Ciceksepeti;

    public async Task<MarketplaceConnectionResult> TestConnectionAsync(MarketplaceCredential credential, CancellationToken cancellationToken)
    {
        var end = DateTimeOffset.UtcNow;
        using var request = Authorized(credential, OrdersUrl(credential), OrdersBody(end.AddHours(-1), end, 0, 1));
        using var response = await Client().SendAsync(request, cancellationToken);
        var body = await MarketplaceHttp.ReadAsync(response, cancellationToken);
        return response.IsSuccessStatusCode
            ? new MarketplaceConnectionResult(true, "Çiçeksepeti bağlantısı kuruldu.")
            : new MarketplaceConnectionResult(false, MarketplaceHttp.Describe(response.StatusCode, body));
    }

    public async Task<IReadOnlyList<MarketplacePulledOrder>> PullOrdersAsync(MarketplaceCredential credential, DateTimeOffset since, CancellationToken cancellationToken)
    {
        var end = DateTimeOffset.UtcNow;
        var start = since < end.AddDays(-14) ? end.AddDays(-14) : since;
        var client = Client();
        var rows = new List<JsonElement>();
        for (var page = 0; page < 20; page++)
        {
            using var request = Authorized(credential, OrdersUrl(credential), OrdersBody(start, end, page, 50));
            using var response = await client.SendAsync(request, cancellationToken);
            var body = await MarketplaceHttp.RequireOkAsync(response, cancellationToken);
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
            var pageRows = MarketplaceJson.Items(document.RootElement, "supplierOrderListWithBranch", "orderList").ToList();
            rows.AddRange(pageRows.Select(row => row.Clone()));
            var pageCount = MarketplaceJson.Integer(document.RootElement, page + 1, "pageCount");
            if (pageRows.Count == 0 || page + 1 >= pageCount)
            {
                break;
            }
        }

        return rows
            .GroupBy(row => MarketplaceJson.Text(row, "orderId", "orderNumber"))
            .Where(group => group.Key.Length > 0)
            .Select(group => MapOrder(group.Key, group.ToList(), DateOnly.FromDateTime(end.UtcDateTime)))
            .Where(order => order is not null)
            .Select(order => order!)
            .ToList();
    }

    public async Task PushStockAsync(MarketplaceCredential credential, IReadOnlyList<MarketplaceStockPush> items, CancellationToken cancellationToken)
    {
        var payload = items
            .Where(item => item.SalePrice is > 0)
            .Select(item => new
            {
                stockCode = string.IsNullOrWhiteSpace(item.Sku) ? item.Barcode : item.Sku,
                stockQuantity = item.Quantity,
                salesPrice = item.SalePrice,
                listPrice = item.SalePrice
            })
            .ToList();
        if (payload.Count == 0)
        {
            return;
        }

        var url = $"{Root(credential)}/api/v1/Products/price-and-stock";
        using var request = Authorized(credential, url, null);
        request.Method = HttpMethod.Put;
        request.Content = JsonContent.Create(new { items = payload }, options: MarketplaceJson.Options);
        using var response = await Client().SendAsync(request, cancellationToken);
        await MarketplaceHttp.RequireOkAsync(response, cancellationToken);
    }

    private static MarketplacePulledOrder? MapOrder(string orderNumber, IReadOnlyList<JsonElement> rows, DateOnly fallbackDate)
    {
        var statuses = rows
            .Select(StatusOf)
            .Where(status => status is not null)
            .Select(status => status!.Value)
            .ToList();
        if (statuses.Count == 0)
        {
            return null;
        }

        var status = statuses.All(item => item == MarketplaceOrderStatus.Cancelled)
            ? MarketplaceOrderStatus.Cancelled
            : statuses.Where(item => item != MarketplaceOrderStatus.Cancelled).DefaultIfEmpty(MarketplaceOrderStatus.New).Max();
        var lines = rows
            .Select(row => new MarketplacePulledLine(
                MarketplaceJson.Text(row, "barcode", "productCode", "code", "stockCode"),
                MarketplaceJson.Number(row, "quantity")))
            .Where(line => line.ExternalBarcode.Length > 0 && line.Quantity > 0)
            .ToList();
        if (lines.Count == 0)
        {
            return null;
        }

        var first = rows[0];
        return new MarketplacePulledOrder(
            orderNumber,
            MarketplaceJson.Date(first, fallbackDate, "orderCreateDate", "orderDate"),
            BlankName(MarketplaceJson.Text(first, "receiverName", "customerName")),
            Blank(MarketplaceJson.Text(first, "receiverCity", "city")),
            Blank(MarketplaceJson.Text(first, "receiverDistrict", "receiverRegion", "district")),
            Blank(MarketplaceJson.Text(first, "cargoNumber", "cargoTrackingNumber")),
            status,
            lines);
    }

    private HttpClient Client() => _httpClientFactory.CreateClient(HttpClientName);

    private HttpRequestMessage Authorized(MarketplaceCredential credential, string url, HttpContent? content)
    {
        var request = MarketplaceHttp.Request(HttpMethod.Post, url, content);
        request.Headers.TryAddWithoutValidation("x-api-key", _secrets.Unprotect(credential.ApiKey));
        MarketplaceHttp.UserAgent(request, "Tasko-Integration");
        return request;
    }

    private string OrdersUrl(MarketplaceCredential credential) => $"{Root(credential)}/api/v1/Order/GetOrders";

    private static StringContent OrdersBody(DateTimeOffset start, DateTimeOffset end, int page, int pageSize)
    {
        var payload = new
        {
            startDate = start.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
            endDate = end.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
            page,
            pageSize
        };
        return MarketplaceHttp.Json(JsonSerializer.Serialize(payload, MarketplaceJson.Options));
    }

    private string Root(MarketplaceCredential credential)
        => credential.IsSandbox
            ? MarketplaceEndpoints.Or(_endpoints.CiceksepetiSandboxBaseUrl, "https://sandbox-apis.ciceksepeti.com")
            : "https://apis.ciceksepeti.com";

    private static MarketplaceOrderStatus? StatusOf(JsonElement row)
    {
        var named = MarketplaceStatusMap.Map(MarketplaceJson.Text(row, "orderProductStatus", "orderItemStatus"));
        if (named is not null)
        {
            return named;
        }

        return MarketplaceJson.Integer(row, 0, "orderItemStatusId") switch
        {
            1 => MarketplaceOrderStatus.New,
            2 => MarketplaceOrderStatus.Packed,
            3 or 5 or 7 => MarketplaceOrderStatus.Shipped,
            11 or 18 => MarketplaceOrderStatus.Cancelled,
            _ => null
        };
    }

    private static string BlankName(string value) => string.IsNullOrWhiteSpace(value) ? "Pazaryeri Müşterisi" : value;

    private static string? Blank(string value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
