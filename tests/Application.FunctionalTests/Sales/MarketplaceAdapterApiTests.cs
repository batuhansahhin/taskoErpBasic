using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Dashboard.Queries.GetOwnerDashboard;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Sales.ChannelPrices.Commands.SaveChannelPrices;
using Tasko.Application.Sales.Marketplace.Commands.UpsertMarketplaceMapping;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Tasko.Infrastructure.Marketplaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

public class MarketplaceAdapterApiTests
{
    private MarketplaceHttpFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new MarketplaceHttpFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task TrendyolOrderJsonPostsMarketplaceSaleAndCancelRestoresStock()
    {
        using var client = await LoginAsync();
        var card = await PrepareAsync(client, SalesChannel.Trendyol, "TY8690000000001", "TY-DEMO");
        var created = await client.PostAsJsonAsync("/api/marketplace-credentials", new
        {
            channel = "Trendyol",
            storeName = "Demo Trendyol",
            supplierOrMerchantId = "555001",
            apiKey = "ty-key",
            apiSecret = "ty-secret",
            isActive = true,
            isSandbox = true
        });
        created.StatusCode.ShouldBe(HttpStatusCode.OK);
        var credentialId = await created.Content.ReadFromJsonAsync<int>();

        var saved = await client.GetStringAsync("/api/marketplace-credentials");
        saved.ShouldNotContain("ty-secret");
        saved.ShouldNotContain("ty-key"); // Sprint 1.9: API anahtarı da maskeli döner.

        _factory.Stub.Handler = request => Json(request.RequestUri!.AbsolutePath.Contains("/orders", StringComparison.Ordinal)
            ? """
              {
                "totalPages": 1,
                "content": [
                  {
                    "orderNumber": "TY-LIVE-1",
                    "orderDate": 1763200000000,
                    "status": "Created",
                    "cargoTrackingNumber": "KRG9001",
                    "shipmentAddress": { "firstName": "Ayşe", "lastName": "Demir", "city": "İstanbul", "district": "Kadıköy" },
                    "lines": [ { "barcode": "TY8690000000001", "quantity": 1 } ]
                  }
                ]
              }
              """
            : "{}");

        var synced = await SyncAsync(client, credentialId);
        synced.Succeeded.ShouldBeTrue(synced.Message);
        synced.Ingested.ShouldBe(1);
        var call = _factory.Stub.Calls.Single(item => item.Uri.Contains("/orders", StringComparison.Ordinal));
        call.Uri.ShouldContain("https://stageapigw.trendyol.com/integration/order/sellers/555001/orders");
        call.Authorization.ShouldStartWith("Basic ");
        (call.UserAgent ?? string.Empty).ShouldContain("555001 - SelfIntegration");

        int orderId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.StockBalances.Single(item => item.StockCardId == card.Id).Quantity.ShouldBe(5m);
            var document = db.StockDocuments.Single(item => item.DocumentType == StockDocumentType.MarketplaceSale);
            document.DocumentNo.ShouldStartWith("PZ-");
            document.Status.ShouldBe(DocumentStatus.Draft);
            var order = db.MarketplaceOrders.Single();
            order.OrderNumber.ShouldBe("TY-LIVE-1");
            orderId = order.Id;
        }

        (await client.PatchAsJsonAsync($"/api/MarketplaceOrders/{orderId}/status", new Tasko.Application.Sales.Marketplace.Commands.SetMarketplaceOrderStatus.SetMarketplaceOrderStatusCommand
        {
            Status = MarketplaceOrderStatus.Shipped
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _factory.Stub.Calls.Clear();
        var pushed = await SyncAsync(client, credentialId);
        pushed.Succeeded.ShouldBeTrue(pushed.Message);
        _factory.Stub.Calls.ShouldContain(item => item.Uri.Contains("/products/price-and-inventory", StringComparison.Ordinal) && item.Body!.Contains("TY8690000000001"));

        _factory.Stub.Calls.Clear();
        _factory.Stub.Handler = request => Json(request.RequestUri!.AbsolutePath.Contains("/orders", StringComparison.Ordinal)
            ? """
              {
                "totalPages": 1,
                "content": [
                  {
                    "orderNumber": "TY-LIVE-1",
                    "status": "Cancelled",
                    "cargoTrackingNumber": "KRG9001",
                    "shipmentAddress": { "firstName": "Ayşe", "lastName": "Demir", "city": "İstanbul", "district": "Kadıköy" },
                    "lines": [ { "barcode": "TY8690000000001", "quantity": 1 } ]
                  }
                ]
              }
              """
            : "{}");
        var cancelled = await SyncAsync(client, credentialId);
        cancelled.Succeeded.ShouldBeTrue(cancelled.Message);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.StockBalances.Single(item => item.StockCardId == card.Id).Quantity.ShouldBe(5m);
            db.StockDocuments.Count(item => item.DocumentType == StockDocumentType.MarketplaceSale).ShouldBe(1);
            db.StockDocuments.Count(item => item.DocumentType == StockDocumentType.ReturnIn).ShouldBe(1);
            db.MarketplaceOrders.Single().Status.ShouldBe(MarketplaceOrderStatus.Cancelled);
        }

        var dashboard = await client.GetFromJsonAsync<OwnerDashboardDto>("/api/Dashboard");
        dashboard!.MarketplaceRevenue.ShouldBe(0m);
    }

    [Test]
    public async Task CiceksepetiOrderJsonPostsMarketplaceSale()
    {
        using var client = await LoginAsync();
        var card = await PrepareAsync(client, SalesChannel.Ciceksepeti, "CS8690000000001", "CS-DEMO");
        var created = await client.PostAsJsonAsync("/api/marketplace-credentials", new
        {
            channel = "Ciceksepeti",
            storeName = "Demo Çiçeksepeti",
            supplierOrMerchantId = "cs-shop",
            apiKey = "cs-key",
            apiSecret = "",
            isActive = true,
            isSandbox = true
        });
        created.StatusCode.ShouldBe(HttpStatusCode.OK);
        var credentialId = await created.Content.ReadFromJsonAsync<int>();

        _factory.Stub.Handler = request => Json(request.RequestUri!.AbsolutePath.Contains("/Order/GetOrders", StringComparison.Ordinal)
            ? """
              {
                "pageCount": 1,
                "supplierOrderListWithBranch": [
                  {
                    "orderId": 44001,
                    "orderCreateDate": "2026-11-15T10:00:00",
                    "receiverName": "Çiçek Müşteri",
                    "receiverCity": "İzmir",
                    "receiverDistrict": "Konak",
                    "cargoNumber": "CS9001",
                    "barcode": "CS8690000000001",
                    "quantity": 1,
                    "orderProductStatus": "Yeni"
                  }
                ]
              }
              """
            : "{}");

        var synced = await SyncAsync(client, credentialId);
        synced.Succeeded.ShouldBeTrue(synced.Message);
        synced.Ingested.ShouldBe(1);
        var call = _factory.Stub.Calls.Single(item => item.Uri.Contains("/Order/GetOrders", StringComparison.Ordinal));
        call.Uri.ShouldContain("https://sandbox-apis.ciceksepeti.com/api/v1/Order/GetOrders");
        call.ApiKey.ShouldBe("cs-key");

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.StockBalances.Single(item => item.StockCardId == card.Id).Quantity.ShouldBe(5m);
        var document = db.StockDocuments.Single(item => item.DocumentType == StockDocumentType.MarketplaceSale);
        document.DocumentNo.ShouldStartWith("PZ-");
        document.Status.ShouldBe(DocumentStatus.Draft);
        var order = db.MarketplaceOrders.Single();
        order.OrderNumber.ShouldBe("44001");
        order.CargoTrackingCode.ShouldBe("CS9001");
        order.Status.ShouldBe(MarketplaceOrderStatus.New);
    }

    private async Task<MarketplaceSyncResult> SyncAsync(HttpClient client, int credentialId)
    {
        var response = await client.PostAsync($"/api/marketplace-credentials/{credentialId}/sync-now", content: null);
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, body);
        return JsonSerializer.Deserialize<MarketplaceSyncResult>(body, JsonSerializerOptions.Web)!;
    }

    private static ChannelPriceInput Price(SalesChannel channel, decimal salePrice)
    {
        return new ChannelPriceInput { Channel = channel, SalePrice = salePrice, VatRate = 20m };
    }

    private static async Task<StockCardLookup> PrepareAsync(HttpClient client, SalesChannel channel, string barcode, string sku)
    {
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var card = lookups.StockCards[0];
        await Receive(client, warehouseId, card.Id);
        var prices = new SaveChannelPricesCommand
        {
            Channels =
            [
                Price(SalesChannel.Store, channel == SalesChannel.Store ? 120m : 80m),
                Price(SalesChannel.Trendyol, channel == SalesChannel.Trendyol ? 120m : 0m),
                Price(SalesChannel.Hepsiburada, channel == SalesChannel.Hepsiburada ? 120m : 0m),
                Price(SalesChannel.Ciceksepeti, channel == SalesChannel.Ciceksepeti ? 120m : 0m)
            ]
        };
        (await client.PutAsJsonAsync($"/api/products/{card.Id}/channel-prices", prices)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.PutAsJsonAsync("/api/MarketplaceMappings", new UpsertMarketplaceMappingCommand
        {
            StockCardId = card.Id,
            Channel = channel,
            ExternalSku = sku,
            ExternalBarcode = barcode
        })).StatusCode.ShouldBe(HttpStatusCode.OK);
        return new StockCardLookup(card.Id);
    }

    private static async Task Receive(HttpClient client, int warehouseId, int stockCardId)
    {
        var received = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = DateOnly.FromDateTime(DateTime.UtcNow),
            WarehouseId = warehouseId,
            Lines =
            [
                new Tasko.Application.Inventory.StockEntries.StockEntryLineInput
                {
                    StockCardId = stockCardId,
                    Quantity = 5m,
                    UnitCost = 10m
                }
            ]
        });
        received.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = await received.Content.ReadFromJsonAsync<int>();
        (await client.PostAsync($"/api/StockEntries/{id}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private async Task<HttpClient> LoginAsync()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            HandleCookies = true,
            AllowAutoRedirect = false
        });
        var response = await client.PostAsJsonAsync(
            "/api/Users/login?useCookies=true",
            new { email = "administrator@localhost", password = "Administrator1!" });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return client;
    }

    private static HttpResponseMessage Json(string json)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
        };
    }

    private sealed record StockCardLookup(int Id);
}

public sealed class MarketplaceHttpFactory : SqliteApiFactory
{
    public MarketplaceHttpStub Stub { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("MarketplaceEndpoints:TrendyolSandboxBaseUrl", "https://stageapigw.trendyol.com");
        builder.UseSetting("MarketplaceEndpoints:HepsiburadaSandboxBaseUrl", "");
        builder.UseSetting("MarketplaceEndpoints:CiceksepetiSandboxBaseUrl", "https://sandbox-apis.ciceksepeti.com");
        builder.ConfigureServices(services =>
        {
            services.AddHttpClient(TrendyolMarketplaceProvider.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => Stub);
            services.AddHttpClient(HepsiburadaMarketplaceProvider.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => Stub);
            services.AddHttpClient(CiceksepetiMarketplaceProvider.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => Stub);
        });
    }
}

public sealed class MarketplaceHttpStub : HttpMessageHandler
{
    public Func<HttpRequestMessage, HttpResponseMessage>? Handler { get; set; }

    public List<StubCall> Calls { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        var apiKey = request.Headers.TryGetValues("x-api-key", out var values) ? values.FirstOrDefault() : null;
        lock (Calls)
        {
            Calls.Add(new StubCall(request.Method.Method, request.RequestUri?.ToString() ?? string.Empty, request.Headers.Authorization?.ToString(), request.Headers.UserAgent.ToString(), apiKey, body));
        }

        return Handler?.Invoke(request) ?? new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    protected override void Dispose(bool disposing)
    {
    }

    public sealed record StubCall(string Method, string Uri, string? Authorization, string? UserAgent, string? ApiKey, string? Body);
}
