using System.Net.Http.Headers;
using System.Text.Json;
using Tasko.Domain.Enums;
using Tasko.Web.Marketplaces;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Hosting;

namespace Tasko.Web.Endpoints;

public class MockMarketplaces : IEndpointGroup
{
    public static string? RoutePrefix => "/mock-marketplaces";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.AddEndpointFilter(async (context, next) =>
        {
            var environment = context.HttpContext.RequestServices.GetRequiredService<IHostEnvironment>();
            if (!environment.IsDevelopment())
            {
                return Results.NotFound();
            }

            return await next(context);
        });

        groupBuilder.MapGet(GetTrendyolMockOrders, "trendyol/integration/order/sellers/{supplierId}/orders");
        groupBuilder.MapPost(PushTrendyolMockStock, "trendyol/integration/inventory/sellers/{supplierId}/products/price-and-inventory");
        groupBuilder.MapGet(GetHepsiburadaMockOrders, "hepsiburada/orders/merchantid/{merchantId}");
        groupBuilder.MapPost(PushHepsiburadaMockStock, "hepsiburada/listings/merchantid/{merchantId}/stock-uploads");
        groupBuilder.MapPost(GetCiceksepetiMockOrders, "ciceksepeti/api/v1/Order/GetOrders");
        groupBuilder.MapPut(PushCiceksepetiMockStock, "ciceksepeti/api/v1/Products/price-and-stock");
        groupBuilder.MapPost(SimulateMockOrder, "simulate-order");
        groupBuilder.MapPost(CancelMockOrder, "cancel-order/{channel}/{orderNumber}");
        groupBuilder.MapGet(GetMockMarketplaceState, "state");
    }

    public static IResult GetTrendyolMockOrders(HttpRequest request, IMockMarketplaceStore store, string supplierId)
    {
        var denied = TrendyolAuth(request, supplierId);
        if (denied is not null)
        {
            return denied;
        }

        var content = store.Orders(SalesChannel.Trendyol).Select(order => new
        {
            shipmentPackageId = order.PackageId,
            orderNumber = order.OrderNumber,
            orderDate = order.CreatedAt.ToUnixTimeMilliseconds(),
            status = order.Status == "Cancelled" ? "Cancelled" : "Created",
            cargoTrackingNumber = order.CargoTrackingCode,
            shipmentAddress = new { fullName = order.CustomerName, city = order.City, district = order.District },
            lines = new[]
            {
                new { barcode = order.Barcode, merchantSku = order.Barcode, quantity = order.Quantity, price = order.Price }
            }
        });
        return Results.Ok(new { totalPages = 1, content });
    }

    public static async Task<IResult> PushTrendyolMockStock(HttpRequest request, IMockMarketplaceStore store, string supplierId)
    {
        var denied = TrendyolAuth(request, supplierId);
        if (denied is not null)
        {
            return denied;
        }

        await RecordItemsAsync(request, SalesChannel.Trendyol, "barcode", "quantity", store);
        return Results.Ok(new { batchRequestId = "mock-ty" });
    }

    public static IResult GetHepsiburadaMockOrders(HttpRequest request, IMockMarketplaceStore store, string merchantId)
    {
        var denied = HepsiburadaAuth(request, merchantId);
        if (denied is not null)
        {
            return denied;
        }

        var items = store.Orders(SalesChannel.Hepsiburada).Select(order => new
        {
            orderNumber = order.OrderNumber,
            orderDate = order.CreatedAt.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            status = order.Status == "Cancelled" ? "Cancelled" : "Open",
            shippingAddress = new { name = order.CustomerName, city = order.City, town = order.District },
            lines = new[]
            {
                new
                {
                    merchantSku = order.Barcode,
                    hbSku = "HBCV0001",
                    quantity = order.Quantity,
                    unitPrice = new { amount = order.Price }
                }
            }
        });
        return Results.Ok(new { items });
    }

    public static async Task<IResult> PushHepsiburadaMockStock(HttpRequest request, IMockMarketplaceStore store, string merchantId)
    {
        var denied = HepsiburadaAuth(request, merchantId);
        if (denied is not null)
        {
            return denied;
        }

        using var document = await ReadAsync(request);
        if (document is not null && document.RootElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in document.RootElement.EnumerateArray())
            {
                Record(store, SalesChannel.Hepsiburada, item, "merchantSku", "availableStock");
            }
        }

        return Results.Ok(new { id = "mock-hb" });
    }

    public static IResult GetCiceksepetiMockOrders(HttpRequest request, IMockMarketplaceStore store)
    {
        var denied = CiceksepetiAuth(request);
        if (denied is not null)
        {
            return denied;
        }

        var rows = store.Orders(SalesChannel.Ciceksepeti).Select(order => new
        {
            orderId = order.PackageId,
            orderItemId = order.PackageId + 1000,
            orderCreateDate = order.CreatedAt.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss"),
            orderItemStatusId = order.Status == "Cancelled" ? 11 : 1,
            cargoNumber = order.CargoTrackingCode,
            receiverName = order.CustomerName,
            receiverCity = order.City,
            receiverDistrict = order.District,
            stockCode = order.Barcode,
            quantity = order.Quantity,
            totalPrice = order.Price
        });
        return Results.Ok(new { pageCount = 1, supplierOrderListWithBranch = rows });
    }

    public static async Task<IResult> PushCiceksepetiMockStock(HttpRequest request, IMockMarketplaceStore store)
    {
        var denied = CiceksepetiAuth(request);
        if (denied is not null)
        {
            return denied;
        }

        await RecordItemsAsync(request, SalesChannel.Ciceksepeti, "stockCode", "stockQuantity", store);
        return Results.Ok(new { });
    }

    public static Ok<MockOrder> SimulateMockOrder(IMockMarketplaceStore store, SimulateMockOrderRequest request)
    {
        var order = store.AddOrder(new MockOrderDraft(
            request.Channel,
            request.ExternalBarcode,
            request.Quantity <= 0 ? 1 : request.Quantity,
            request.CustomerName,
            request.City,
            request.District,
            request.CargoTrackingCode,
            request.Price));
        return TypedResults.Ok(order);
    }

    public static IResult CancelMockOrder(IMockMarketplaceStore store, string channel, string orderNumber)
    {
        if (!Enum.TryParse<SalesChannel>(channel, true, out var parsed) || parsed is SalesChannel.Store or SalesChannel.B2C)
        {
            return Results.BadRequest();
        }

        return store.Cancel(parsed, orderNumber) ? Results.NoContent() : Results.NotFound();
    }

    public static Ok<MockMarketplaceState> GetMockMarketplaceState(IMockMarketplaceStore store)
    {
        return TypedResults.Ok(store.Snapshot());
    }

    private static IResult? TrendyolAuth(HttpRequest request, string supplierId)
    {
        if (!TryBasic(request, out var user, out var secret) || string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(secret))
        {
            return Results.Unauthorized();
        }

        var agent = request.Headers.UserAgent.ToString();
        return string.Equals(agent, $"{supplierId} - SelfIntegration", StringComparison.Ordinal)
            ? null
            : Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    private static IResult? HepsiburadaAuth(HttpRequest request, string merchantId)
    {
        if (!TryBasic(request, out var user, out var secret)
            || !string.Equals(user, merchantId, StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(secret))
        {
            return Results.Unauthorized();
        }

        var agent = request.Headers.UserAgent.ToString();
        return string.Equals(agent, $"{merchantId}_dev", StringComparison.Ordinal)
            ? null
            : Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    private static IResult? CiceksepetiAuth(HttpRequest request)
    {
        if (!request.Headers.TryGetValue("x-api-key", out var key) || string.IsNullOrWhiteSpace(key.ToString()))
        {
            return Results.Unauthorized();
        }

        return string.Equals(request.Headers.UserAgent.ToString(), "Tasko-Integration", StringComparison.Ordinal)
            ? null
            : Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    private static bool TryBasic(HttpRequest request, out string user, out string secret)
    {
        user = string.Empty;
        secret = string.Empty;
        if (!AuthenticationHeaderValue.TryParse(request.Headers.Authorization.ToString(), out var header)
            || !string.Equals(header.Scheme, "Basic", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(header.Parameter))
        {
            return false;
        }

        string decoded;
        try
        {
            decoded = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(header.Parameter));
        }
        catch (FormatException)
        {
            return false;
        }

        var split = decoded.Split(':', 2);
        if (split.Length != 2)
        {
            return false;
        }

        user = split[0];
        secret = split[1];
        return true;
    }

    private static async Task RecordItemsAsync(HttpRequest request, SalesChannel channel, string codeName, string quantityName, IMockMarketplaceStore store)
    {
        using var document = await ReadAsync(request);
        if (document is null || !document.RootElement.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var item in items.EnumerateArray())
        {
            Record(store, channel, item, codeName, quantityName);
        }
    }

    private static void Record(IMockMarketplaceStore store, SalesChannel channel, JsonElement item, string codeName, string quantityName)
    {
        if (!item.TryGetProperty(codeName, out var code) || code.ValueKind != JsonValueKind.String)
        {
            return;
        }

        var quantity = 0;
        if (item.TryGetProperty(quantityName, out var amount) && amount.TryGetInt32(out var whole))
        {
            quantity = whole;
        }

        store.RecordStock(channel, code.GetString() ?? string.Empty, quantity);
    }

    private static async Task<JsonDocument?> ReadAsync(HttpRequest request)
    {
        if (request.ContentLength == 0)
        {
            return null;
        }

        try
        {
            return await JsonDocument.ParseAsync(request.Body);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

public sealed class SimulateMockOrderRequest
{
    public SalesChannel Channel { get; set; }

    public string ExternalBarcode { get; set; } = string.Empty;

    public decimal Quantity { get; set; } = 1;

    public string? CustomerName { get; set; }

    public string? City { get; set; }

    public string? District { get; set; }

    public string? CargoTrackingCode { get; set; }

    public decimal? Price { get; set; }
}
