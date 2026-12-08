using System.Net;
using System.Net.Http.Json;
using System.Text;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Sales.ChannelPrices.Commands.SaveChannelPrices;
using Tasko.Application.Sales.Marketplace.Commands.UpsertMarketplaceMapping;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

public class MarketplaceRateLimitApiTests
{
    private MarketplaceHttpFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new MarketplaceHttpFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task UnchangedStockIsSkippedAndChangedStockGoesInOneBatch()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var first = lookups.StockCards[0];
        var second = lookups.StockCards[1];
        await Receive(client, warehouseId, first.Id);
        await Receive(client, warehouseId, second.Id);
        await Price(client, first.Id);
        await Price(client, second.Id);
        await Map(client, first.Id, "TY-SAME");
        await Map(client, second.Id, "TY-OTHER");
        var credentialId = await CreateStore(client);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var store = db.MarketplaceCredentials.Single(item => item.Id == credentialId);
            foreach (var mapping in db.MarketplaceProductMappings.Where(item => item.Channel == SalesChannel.Trendyol))
            {
                mapping.LastSyncedQuantity = 5;
            }

            db.MarketplaceStockSyncs.Add(Queue(store.CompanyId, warehouseId, first.Id));
            db.MarketplaceStockSyncs.Add(Queue(store.CompanyId, warehouseId, second.Id));
            db.SaveChanges();
        }

        _factory.Stub.Handler = request => Json(request.RequestUri!.AbsolutePath.Contains("/orders", StringComparison.Ordinal)
            ? """{"totalPages":1,"content":[]}"""
            : "{}");
        (await Sync(client, credentialId)).Succeeded.ShouldBeTrue();
        _factory.Stub.Calls.ShouldNotContain(call => call.Uri.Contains("/products/price-and-inventory", StringComparison.Ordinal));

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var store = db.MarketplaceCredentials.Single(item => item.Id == credentialId);
            db.MarketplaceProductMappings.Single(item => item.ExternalBarcode == "TY-OTHER").LastSyncedQuantity = 1;
            db.MarketplaceStockSyncs.Add(Queue(store.CompanyId, warehouseId, first.Id));
            db.MarketplaceStockSyncs.Add(Queue(store.CompanyId, warehouseId, second.Id));
            db.SaveChanges();
        }

        _factory.Stub.Calls.Clear();
        (await Sync(client, credentialId)).Succeeded.ShouldBeTrue();
        var stockCalls = _factory.Stub.Calls.Where(call => call.Uri.Contains("/products/price-and-inventory", StringComparison.Ordinal)).ToList();
        stockCalls.Count.ShouldBe(1);
        var body = stockCalls[0].Body ?? string.Empty;
        body.ShouldContain("TY-OTHER");
        body.ShouldNotContain("TY-SAME");
    }

    [Test]
    public async Task TooManyRequestsPausesTheStoreForTenMinutes()
    {
        using var client = await LoginAsync();
        var credentialId = await CreateStore(client);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var store = db.MarketplaceCredentials.Single(item => item.Id == credentialId);
            store.NextSyncAt = DateTime.UtcNow.AddMinutes(-1);
            store.SyncIntervalMinutes = 5;
            db.SaveChanges();
        }

        _factory.Stub.Handler = _ => new HttpResponseMessage(HttpStatusCode.TooManyRequests)
        {
            Content = new StringContent("{\"message\":\"slow down\"}", Encoding.UTF8, "application/json")
        };

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var sync = scope.ServiceProvider.GetRequiredService<IMarketplaceSyncService>();
            await sync.SyncActiveAsync(CancellationToken.None);
            var callsAfterFirst = _factory.Stub.Calls.Count;
            await sync.SyncActiveAsync(CancellationToken.None);
            _factory.Stub.Calls.Count.ShouldBe(callsAfterFirst);
        }

        using var verify = _factory.Services.CreateScope();
        var database = verify.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var log = database.IntegrationLogs.Single();
        log.MarketplaceCredentialId.ShouldBe(credentialId);
        log.IsSuccess.ShouldBeFalse();
        log.FriendlyMessage.ShouldBe("Pazaryeri istek limiti nedeniyle 10 dakika bekleme moduna alındı");
        (log.TechnicalDetail ?? string.Empty).ShouldContain("429");
        var storeAfter = database.MarketplaceCredentials.Single(item => item.Id == credentialId);
        storeAfter.NextSyncAt.ShouldNotBeNull();
        storeAfter.NextSyncAt!.Value.ShouldBeGreaterThan(DateTime.UtcNow.AddMinutes(9));
        storeAfter.NextSyncAt.Value.ShouldBeLessThan(DateTime.UtcNow.AddMinutes(11));
        storeAfter.SyncIntervalMinutes.ShouldBe(5);
    }

    private static MarketplaceStockSync Queue(int companyId, int warehouseId, int stockCardId)
    {
        return new MarketplaceStockSync
        {
            CompanyId = companyId,
            WarehouseId = warehouseId,
            StockCardId = stockCardId,
            Quantity = 5,
            Status = MarketplaceStockSync.Queued
        };
    }

    private static async Task Receive(HttpClient client, int warehouseId, int stockCardId)
    {
        var received = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = DateOnly.FromDateTime(DateTime.UtcNow),
            WarehouseId = warehouseId,
            Lines = [new Tasko.Application.Inventory.StockEntries.StockEntryLineInput { StockCardId = stockCardId, Quantity = 5m, UnitCost = 10m }]
        });
        received.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = await received.Content.ReadFromJsonAsync<int>();
        (await client.PostAsync($"/api/StockEntries/{id}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static async Task Price(HttpClient client, int stockCardId)
    {
        var command = new SaveChannelPricesCommand
        {
            Channels =
            [
                new ChannelPriceInput { Channel = SalesChannel.Store, SalePrice = 80m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Trendyol, SalePrice = 120m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Hepsiburada, SalePrice = 0m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Ciceksepeti, SalePrice = 0m, VatRate = 20m }
            ]
        };
        (await client.PutAsJsonAsync($"/api/products/{stockCardId}/channel-prices", command)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static async Task Map(HttpClient client, int stockCardId, string barcode)
    {
        (await client.PutAsJsonAsync("/api/MarketplaceMappings", new UpsertMarketplaceMappingCommand
        {
            StockCardId = stockCardId,
            Channel = SalesChannel.Trendyol,
            ExternalSku = barcode,
            ExternalBarcode = barcode
        })).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static async Task<int> CreateStore(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/marketplace-credentials", new
        {
            channel = "Trendyol",
            storeName = "Limit Mağaza",
            supplierOrMerchantId = "555001",
            apiKey = "ty-key",
            apiSecret = "ty-secret",
            isActive = true,
            isSandbox = true,
            syncIntervalMinutes = 5
        });
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, body);
        return int.Parse(body);
    }

    private static async Task<MarketplaceSyncResult> Sync(HttpClient client, int credentialId)
    {
        var response = await client.PostAsync($"/api/marketplace-credentials/{credentialId}/sync-now", content: null);
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, body);
        return System.Text.Json.JsonSerializer.Deserialize<MarketplaceSyncResult>(body, System.Text.Json.JsonSerializerOptions.Web)!;
    }

    private static HttpResponseMessage Json(string json)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
    }

    private async Task<HttpClient> LoginAsync()
    {
        var client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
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
}
