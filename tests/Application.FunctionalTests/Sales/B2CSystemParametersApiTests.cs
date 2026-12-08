using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Inventory.StockCards.Commands.CreateStockCard;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Sales.ChannelPrices.Commands.SaveChannelPrices;
using Tasko.Application.Sales.Storefront.Commands.ManageB2CSystemParameters;
using Tasko.Application.Sales.Storefront.Commands.PreviewB2CIntegrationQuery;
using Tasko.Application.Sales.Storefront.Commands.SaveB2CCatalogItem;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

public class B2CSystemParametersApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task UnpublishWhenOutOfStockAndSelectPreviewRules()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var categoryId = await FirstSellableCategoryIdAsync(client);

        (await client.PutAsJsonAsync("/api/B2CAdmin/system-parameters", new UpdateB2CSystemParametersCommand
        {
            UnpublishWhenOutOfStock = true,
            HideUncategorizedProducts = true,
            AutoCreateListingForNewProducts = true,
            UseStorePriceWhenB2CPriceZero = true,
            AllowCustomerCancelBeforeShipment = true,
            SafetyStockBuffer = 0,
            UnpaidWireTransferCancelHours = 0
        })).StatusCode.ShouldBe(HttpStatusCode.OK);

        var created = await client.PostAsJsonAsync("/api/StockCards", new CreateStockCardCommand
        {
            CategoryId = categoryId,
            Name = "Stok Bitince Unpublish",
            Barcode = "8691888000001",
            CardType = StockCardType.Commercial,
            UnitCode = "AD",
            CanPurchase = true,
            CanSell = true,
            PurchaseVatRate = 20m,
            SalesVatRate = 20m
        });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var productId = await created.Content.ReadFromJsonAsync<int>();

        await Receive(client, warehouseId, productId, 2m, 10m);
        (await client.PutAsJsonAsync($"/api/products/{productId}/channel-prices", new SaveChannelPricesCommand
        {
            StockCardId = productId,
            Channels =
            [
                new ChannelPriceInput { Channel = SalesChannel.Store, SalePrice = 50m, VatRate = 20m, IsActive = true },
                new ChannelPriceInput { Channel = SalesChannel.Trendyol, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Hepsiburada, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Ciceksepeti, VatRate = 20m }
            ]
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await client.PutAsJsonAsync($"/api/B2CAdmin/catalog/{productId}", new SaveB2CCatalogItemCommand
        {
            CategoryId = categoryId,
            IsPublished = true,
            SalePrice = 55m,
            IsFeatured = false,
            DisplayOrder = 20
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            (await db.B2CProductListings.SingleAsync(item => item.ProductId == productId)).IsPublished.ShouldBeTrue();
        }

        await Receive(client, warehouseId, productId, -2m, 10m);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var listing = await db.B2CProductListings.SingleAsync(item => item.ProductId == productId);
            listing.IsPublished.ShouldBeFalse();
        }

        var preview = await client.PostAsJsonAsync("/api/B2CAdmin/integration-queries/preview",
            new PreviewB2CIntegrationQueryCommand(B2CPreviewTables.Listings));
        preview.StatusCode.ShouldBe(HttpStatusCode.OK, await preview.Content.ReadAsStringAsync());
        var previewDto = await preview.Content.ReadFromJsonAsync<B2CIntegrationQueryPreviewDto>();
        previewDto!.Columns.ShouldContain("ProductId");
        previewDto.RowCount.ShouldBeGreaterThan(0);

        var config = await client.PostAsJsonAsync("/api/B2CAdmin/integration-queries/preview",
            new PreviewB2CIntegrationQueryCommand(B2CPreviewTables.Config));
        var configDto = await config.Content.ReadFromJsonAsync<B2CIntegrationQueryPreviewDto>();
        configDto!.Columns.ShouldNotContain("ApiKey");

        // Sprint 1.8: serbest SQL artık kabul edilmez; tablo yalnızca izinli anahtarlardan biri olabilir.
        var rawSql = await client.PostAsJsonAsync("/api/B2CAdmin/integration-queries/preview",
            new { sql = "SELECT * FROM B2CProductListings" });
        rawSql.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var drop = await client.PostAsJsonAsync("/api/B2CAdmin/integration-queries/preview",
            new PreviewB2CIntegrationQueryCommand("DROP TABLE B2CProductListings"));
        drop.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var otherTable = await client.PostAsJsonAsync("/api/B2CAdmin/integration-queries/preview",
            new PreviewB2CIntegrationQueryCommand("AspNetUsers"));
        otherTable.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private static async Task Receive(HttpClient client, int warehouseId, int stockCardId, decimal quantity, decimal unitCost)
    {
        var created = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = quantity < 0 ? StockDocumentType.WasteOut : StockDocumentType.ManualEntry,
            DocumentDate = DateOnly.FromDateTime(DateTime.UtcNow),
            WarehouseId = warehouseId,
            Lines =
            [
                new Tasko.Application.Inventory.StockEntries.StockEntryLineInput
                {
                    StockCardId = stockCardId,
                    Quantity = Math.Abs(quantity),
                    UnitCost = unitCost
                }
            ]
        });
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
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
