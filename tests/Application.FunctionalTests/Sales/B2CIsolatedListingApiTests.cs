using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Inventory.StockCards.Commands.CreateStockCard;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Sales.ChannelPrices.Commands.SaveChannelPrices;
using Tasko.Application.Sales.Storefront.Commands.ManageB2CIntegration;
using Tasko.Application.Sales.Storefront.Commands.SaveB2CCatalogItem;
using Tasko.Application.Sales.Storefront.Commands.SyncB2CProductsExternal;
using Tasko.Application.Sales.Storefront.Commands.UpdateB2CSettings;
using Tasko.Application.Sales.Storefront.Queries.GetB2CIntegrationSchemaInfo;
using Tasko.Application.Sales.Storefront.Queries.GetStorefrontCatalog;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

public class B2CIsolatedListingApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task IsolatedListingUpdateReflectsOnStorefrontAndExternalSyncLogs()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var categoryId = await FirstSellableCategoryIdAsync(client);

        var created = await client.PostAsJsonAsync("/api/StockCards", new CreateStockCardCommand
        {
            CategoryId = categoryId,
            Name = "Izole Listing Urun",
            Barcode = "8691999000001",
            CardType = StockCardType.Commercial,
            UnitCode = "AD",
            CanPurchase = true,
            CanSell = true,
            PurchaseVatRate = 20m,
            SalesVatRate = 20m
        });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var productId = await created.Content.ReadFromJsonAsync<int>();

        await Receive(client, warehouseId, productId, 5m, 20m);

        (await client.PutAsJsonAsync($"/api/products/{productId}/channel-prices", new SaveChannelPricesCommand
        {
            StockCardId = productId,
            Channels =
            [
                new ChannelPriceInput { Channel = SalesChannel.Store, SalePrice = 200m, VatRate = 20m, IsActive = true },
                new ChannelPriceInput { Channel = SalesChannel.Trendyol, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Hepsiburada, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Ciceksepeti, VatRate = 20m }
            ]
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await client.PutAsJsonAsync($"/api/B2CAdmin/catalog/{productId}", new SaveB2CCatalogItemCommand
        {
            CategoryId = categoryId,
            IsPublished = true,
            SalePrice = 175m,
            IsFeatured = true,
            DisplayOrder = 5
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var listing = await db.B2CProductListings.SingleAsync(item => item.ProductId == productId);
            listing.B2CPrice.ShouldBe(175m);
            listing.IsPublished.ShouldBeTrue();

            listing.B2CPrice = 133.5m;
            listing.CustomTitle = "Vitrin Ozel Baslik";
            listing.SyncSource = "ExternalSql";
            listing.LastSyncedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
        }

        var products = await client.GetFromJsonAsync<List<StorefrontProductDto>>("/api/Storefront/products");
        var visible = products!.Single(item => item.Id == productId);
        visible.SalePrice.ShouldBe(133.5m);
        visible.Name.ShouldBe("Vitrin Ozel Baslik");

        var integration = await client.PutAsJsonAsync("/api/B2CAdmin/integration", new UpdateB2CIntegrationCommand
        {
            IsStorefrontActive = true,
            AutoSyncNewProducts = true,
            SyncIntervalMinutes = 30,
            RotateApiKey = true
        });
        integration.StatusCode.ShouldBe(HttpStatusCode.OK);
        var config = await integration.Content.ReadFromJsonAsync<B2CIntegrationDto>();
        config!.ApiKey.ShouldNotBeNullOrWhiteSpace();

        using var external = _factory.CreateClient();
        external.DefaultRequestHeaders.Add("X-B2C-Api-Key", config.ApiKey);
        var sync = await external.PostAsJsonAsync("/api/b2c-integration/sync-products", new SyncB2CProductsExternalCommand
        {
            Items =
            [
                new B2CExternalProductSyncItem
                {
                    Barcode = "8691999000001",
                    B2CPrice = 120m,
                    IsPublished = true,
                    DisplayOrder = 15,
                    CustomTitle = "Dis API Baslik"
                }
            ]
        });
        sync.StatusCode.ShouldBe(HttpStatusCode.OK, await sync.Content.ReadAsStringAsync());
        var syncResult = await sync.Content.ReadFromJsonAsync<SyncB2CProductsExternalResult>();
        syncResult!.UpdatedCount.ShouldBe(1);

        var afterSync = await client.GetFromJsonAsync<List<StorefrontProductDto>>("/api/Storefront/products");
        var synced = afterSync!.Single(item => item.Id == productId);
        synced.SalePrice.ShouldBe(120m);
        synced.Name.ShouldBe("Dis API Baslik");
        synced.DisplayOrder.ShouldBe(15);

        var schema = await external.GetFromJsonAsync<B2CIntegrationSchemaInfoDto>("/api/b2c-integration/schema-info");
        schema!.Tables.ShouldContain(item => item.TableName == "B2CProductListings");
        schema.Stats.PublishedCount.ShouldBeGreaterThanOrEqualTo(1);

        var logs = await client.GetFromJsonAsync<List<B2CIntegrationLogDto>>("/api/B2CAdmin/integration/logs");
        logs!.ShouldContain(item => item.Source == "ExternalApi" && item.Operation == "SyncProducts" && item.IsSuccess);
    }

    private static async Task Receive(HttpClient client, int warehouseId, int stockCardId, decimal quantity, decimal unitCost)
    {
        var created = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = DateOnly.FromDateTime(DateTime.UtcNow),
            WarehouseId = warehouseId,
            Lines =
            [
                new Tasko.Application.Inventory.StockEntries.StockEntryLineInput
                {
                    StockCardId = stockCardId,
                    Quantity = quantity,
                    UnitCost = unitCost
                }
            ]
        });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = await created.Content.ReadFromJsonAsync<int>();
        (await client.PostAsync($"/api/StockEntries/{id}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static async Task<int> FirstSellableCategoryIdAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/StockCategories");
        response.EnsureSuccessStatusCode();
        using var document = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        foreach (var item in document.RootElement.EnumerateArray())
        {
            var code = item.GetProperty("code").GetString();
            if (!string.Equals(code, "000", StringComparison.Ordinal))
            {
                return item.GetProperty("id").GetInt32();
            }
        }

        return document.RootElement[0].GetProperty("id").GetInt32();
    }

    private async Task<HttpClient> LoginAsync()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            HandleCookies = true,
            AllowAutoRedirect = false
        });
        var login = await client.PostAsJsonAsync(
            "/api/Users/login?useCookies=true",
            new { email = "administrator@localhost", password = "Administrator1!" });
        login.EnsureSuccessStatusCode();
        return client;
    }
}
