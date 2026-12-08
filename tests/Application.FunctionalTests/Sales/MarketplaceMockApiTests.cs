using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Sales.ChannelPrices.Commands.SaveChannelPrices;
using Tasko.Application.Sales.Marketplace.Commands.UpsertMarketplaceMapping;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Tasko.Infrastructure.Marketplaces;
using Tasko.Web.Marketplaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

public class MarketplaceMockApiTests
{
    private MarketplaceMockFactory _factory = null!;

    [SetUp]
    public void SetUp()
    {
        _factory = new MarketplaceMockFactory();
        _factory.Services.GetRequiredService<MockLoopbackHandler>().InnerHandler = _factory.Server.CreateHandler();
    }

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [TestCase(SalesChannel.Trendyol, "123456", "ty-key-123456789012", "ty-secret-12345678")]
    [TestCase(SalesChannel.Hepsiburada, "a1b2c3d4-e5f6-7890-abcd-ef1234567890", "hb-key", "hb-service-key")]
    [TestCase(SalesChannel.Ciceksepeti, "cs-shop", "cs-sandbox-key", "")]
    public async Task MockOrderSyncCutsPzDocumentAndPushesStockBack(SalesChannel channel, string supplierId, string apiKey, string apiSecret)
    {
        using var client = await LoginAsync();
        if (channel == SalesChannel.Trendyol)
        {
            (await client.GetAsync($"/mock-marketplaces/trendyol/integration/order/sellers/{supplierId}/orders")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            using var forbidden = new HttpRequestMessage(HttpMethod.Get, $"/mock-marketplaces/trendyol/integration/order/sellers/{supplierId}/orders");
            forbidden.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes("key:secret")));
            forbidden.Headers.TryAddWithoutValidation("User-Agent", $"{supplierId} - Tasko");
            (await client.SendAsync(forbidden)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        var barcode = $"{channel}-8690000000001";
        var card = await PrepareAsync(client, channel, barcode);
        var createdCredential = await client.PostAsJsonAsync("/api/marketplace-credentials", new
        {
            channel = channel.ToString(),
            storeName = "Mock Mağaza",
            supplierOrMerchantId = supplierId,
            apiKey,
            apiSecret,
            isActive = true,
            isSandbox = true
        });
        createdCredential.StatusCode.ShouldBe(HttpStatusCode.OK);
        var credentialId = await createdCredential.Content.ReadFromJsonAsync<int>();

        var planted = await client.PostAsJsonAsync("/mock-marketplaces/simulate-order", new
        {
            channel = channel.ToString(),
            externalBarcode = barcode,
            quantity = 1,
            customerName = "Ayşe Yılmaz",
            city = "Kocaeli",
            district = "İzmit"
        });
        planted.StatusCode.ShouldBe(HttpStatusCode.OK);
        var plantedBody = await planted.Content.ReadAsStringAsync();
        var orderNumber = JsonSerializer.Deserialize<MockOrder>(plantedBody, JsonSerializerOptions.Web)!.OrderNumber;

        var synced = await SyncAsync(client, credentialId);
        synced.Succeeded.ShouldBeTrue(synced.Message);
        synced.Ingested.ShouldBe(1);
        synced.StockPushed.ShouldBe(0);

        int orderId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.StockBalances.Single(item => item.StockCardId == card.Id).Quantity.ShouldBe(5m);
            db.StockDocuments.Single(item => item.DocumentType == StockDocumentType.MarketplaceSale).Status.ShouldBe(DocumentStatus.Draft);
            var order = db.MarketplaceOrders.Single();
            order.OrderNumber.ShouldBe(orderNumber);
            order.CustomerName.ShouldBe("Ayşe Yılmaz");
            order.City.ShouldBe("Kocaeli");
            orderId = order.Id;
        }

        (await client.PatchAsJsonAsync($"/api/MarketplaceOrders/{orderId}/status", new Tasko.Application.Sales.Marketplace.Commands.SetMarketplaceOrderStatus.SetMarketplaceOrderStatusCommand
        {
            Status = MarketplaceOrderStatus.Shipped
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var shipped = await SyncAsync(client, credentialId);
        shipped.StockPushed.ShouldBe(1);

        var state = await client.GetFromJsonAsync<MockMarketplaceState>("/mock-marketplaces/state");
        state!.Stock.ShouldContain(item => item.Channel == channel && item.Barcode == barcode && item.Quantity == 4);

        (await client.PostAsync($"/mock-marketplaces/cancel-order/{channel}/{orderNumber}", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var cancelled = await SyncAsync(client, credentialId);
        cancelled.Succeeded.ShouldBeTrue(cancelled.Message);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.StockBalances.Single(item => item.StockCardId == card.Id).Quantity.ShouldBe(5m);
            db.MarketplaceOrders.Single().Status.ShouldBe(MarketplaceOrderStatus.Cancelled);
        }

        var after = await client.GetFromJsonAsync<MockMarketplaceState>("/mock-marketplaces/state");
        after!.Stock.ShouldContain(item => item.Channel == channel && item.Barcode == barcode && item.Quantity == 5);
        after.Orders.Single().Status.ShouldBe("Cancelled");
    }

    /// <summary>Sprint 2.3: arka plan senkronu kullanıcısızdır; ingest rol kontrolüne takılmadan sipariş işler.</summary>
    [Test]
    public async Task BackgroundSyncWithoutUserIngestsOrders()
    {
        using var client = await LoginAsync();
        const string barcode = "BG-8690000000009";
        await PrepareAsync(client, SalesChannel.Trendyol, barcode);
        var createdCredential = await client.PostAsJsonAsync("/api/marketplace-credentials", new
        {
            channel = "Trendyol",
            storeName = "Arka Plan Mağaza",
            supplierOrMerchantId = "123456",
            apiKey = "ty-key-123456789012",
            apiSecret = "ty-secret-12345678",
            isActive = true,
            isSandbox = true
        });
        var credentialId = await createdCredential.Content.ReadFromJsonAsync<int>();
        (await client.PostAsJsonAsync("/mock-marketplaces/simulate-order", new
        {
            channel = "Trendyol",
            externalBarcode = barcode,
            quantity = 1,
            customerName = "Arka Plan Müşteri",
            city = "Bursa"
        })).StatusCode.ShouldBe(HttpStatusCode.OK);

        using var scope = _factory.Services.CreateScope();
        var sync = scope.ServiceProvider.GetRequiredService<IMarketplaceSyncService>();
        var result = await sync.SyncCredentialAsync(credentialId, CancellationToken.None);
        result.Succeeded.ShouldBeTrue(result.Message);
        result.Ingested.ShouldBe(1);
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().MarketplaceOrders
            .Single().CustomerName.ShouldBe("Arka Plan Müşteri");
    }

    private async Task<MarketplaceSyncResult> SyncAsync(HttpClient client, int credentialId)
    {
        var response = await client.PostAsync($"/api/marketplace-credentials/{credentialId}/sync-now", content: null);
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, body);
        return JsonSerializer.Deserialize<MarketplaceSyncResult>(body, JsonSerializerOptions.Web)!;
    }

    private static async Task<StockCardLookup> PrepareAsync(HttpClient client, SalesChannel channel, string barcode)
    {
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var card = lookups.StockCards[0];
        var received = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = DateOnly.FromDateTime(DateTime.UtcNow),
            WarehouseId = warehouseId,
            Lines =
            [
                new Tasko.Application.Inventory.StockEntries.StockEntryLineInput
                {
                    StockCardId = card.Id,
                    Quantity = 5m,
                    UnitCost = 10m
                }
            ]
        });
        received.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = await received.Content.ReadFromJsonAsync<int>();
        (await client.PostAsync($"/api/StockEntries/{id}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.PutAsJsonAsync($"/api/products/{card.Id}/channel-prices", new SaveChannelPricesCommand
        {
            Channels =
            [
                Price(SalesChannel.Store, 80m),
                Price(SalesChannel.Trendyol, channel == SalesChannel.Trendyol ? 120m : 0m),
                Price(SalesChannel.Hepsiburada, channel == SalesChannel.Hepsiburada ? 120m : 0m),
                Price(SalesChannel.Ciceksepeti, channel == SalesChannel.Ciceksepeti ? 120m : 0m)
            ]
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.PutAsJsonAsync("/api/MarketplaceMappings", new UpsertMarketplaceMappingCommand
        {
            StockCardId = card.Id,
            Channel = channel,
            ExternalBarcode = barcode
        })).StatusCode.ShouldBe(HttpStatusCode.OK);
        return new StockCardLookup(card.Id);
    }

    private static ChannelPriceInput Price(SalesChannel channel, decimal salePrice)
        => new() { Channel = channel, SalePrice = salePrice, VatRate = 20m };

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

    private sealed record StockCardLookup(int Id);
}

public sealed class MockLoopbackHandler : DelegatingHandler
{
    protected override void Dispose(bool disposing)
    {
    }
}

public sealed class MarketplaceMockFactory : SqliteApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
        {
            services.AddSingleton<MockLoopbackHandler>();
            services.AddHttpClient(TrendyolMarketplaceProvider.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(sp => sp.GetRequiredService<MockLoopbackHandler>());
            services.AddHttpClient(HepsiburadaMarketplaceProvider.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(sp => sp.GetRequiredService<MockLoopbackHandler>());
            services.AddHttpClient(CiceksepetiMarketplaceProvider.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(sp => sp.GetRequiredService<MockLoopbackHandler>());
        });
    }
}
