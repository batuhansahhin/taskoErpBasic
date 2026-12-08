using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Inventory.StockCards.Commands.CreateStockCard;
using Tasko.Application.Inventory.StockCategories.Commands.CreateStockCategory;
using Tasko.Application.Inventory.StockCategories.Queries.GetStockCategories;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Sales.ChannelPrices.Commands.SaveChannelPrices;
using Tasko.Application.Sales.Storefront.Commands.BulkUpdateB2CCatalog;
using Tasko.Application.Sales.Storefront.Commands.ImportB2CCatalogExcel;
using Tasko.Application.Sales.Storefront.Commands.SaveB2CCatalogItem;
using Tasko.Application.Sales.Storefront.Queries.GetB2CCatalog;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

public class B2CCatalogBulkApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task BulkCategoryAndPercentagePriceThenExcelRoundTrip()
    {
        using var client = await LoginAsync();
        var categories = await client.GetFromJsonAsync<List<StockCategoryListItemDto>>("/api/StockCategories");
        var sourceCategory = categories![0];

        var targetCreate = await client.PostAsJsonAsync("/api/StockCategories", new CreateStockCategoryCommand
        {
            Code = "B2CBULK",
            Name = "B2C Bulk Hedef",
            DefaultVatRate = 20m
        });
        targetCreate.StatusCode.ShouldBe(HttpStatusCode.Created);
        var targetCategoryId = await targetCreate.Content.ReadFromJsonAsync<int>();

        var createdIds = new List<int>();
        for (var index = 1; index <= 22; index++)
        {
            var created = await client.PostAsJsonAsync("/api/StockCards", new CreateStockCardCommand
            {
                CategoryId = sourceCategory.Id,
                Name = $"B2C Bulk {index:D2}",
                Barcode = $"8691000000{index:D3}",
                CardType = StockCardType.Commercial,
                UnitCode = "AD",
                CanPurchase = true,
                CanSell = true,
                PurchaseVatRate = 20m,
                SalesVatRate = 20m
            });
            created.StatusCode.ShouldBe(HttpStatusCode.Created);
            createdIds.Add(await created.Content.ReadFromJsonAsync<int>());
        }

        foreach (var id in createdIds)
        {
            (await client.PutAsJsonAsync($"/api/products/{id}/channel-prices", new SaveChannelPricesCommand
            {
                StockCardId = id,
                Channels =
                [
                    new ChannelPriceInput { Channel = SalesChannel.Store, SalePrice = 100m, VatRate = 20m, IsActive = true },
                    new ChannelPriceInput { Channel = SalesChannel.Trendyol, VatRate = 20m },
                    new ChannelPriceInput { Channel = SalesChannel.Hepsiburada, VatRate = 20m },
                    new ChannelPriceInput { Channel = SalesChannel.Ciceksepeti, VatRate = 20m }
                ]
            })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

            (await client.PutAsJsonAsync($"/api/B2CAdmin/catalog/{id}", new SaveB2CCatalogItemCommand
            {
                CategoryId = sourceCategory.Id,
                IsPublished = true,
                SalePrice = 100m,
                IsFeatured = false,
                DisplayOrder = 100
            })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        var categoryBulk = await client.PostAsJsonAsync("/api/B2CAdmin/products/bulk-update", new BulkUpdateB2CCatalogCommand
        {
            Action = B2CCatalogBulkAction.SetCategory,
            StockCardIds = createdIds,
            CategoryId = targetCategoryId
        });
        categoryBulk.StatusCode.ShouldBe(HttpStatusCode.OK);
        var categoryResult = await categoryBulk.Content.ReadFromJsonAsync<BulkUpdateB2CCatalogResult>();
        categoryResult!.UpdatedCount.ShouldBe(22);

        var priceBulk = await client.PostAsJsonAsync("/api/B2CAdmin/products/bulk-update", new BulkUpdateB2CCatalogCommand
        {
            Action = B2CCatalogBulkAction.UpdatePrice,
            StockCardIds = createdIds,
            PriceMode = B2CCatalogPriceMode.PercentageAdjust,
            Percentage = -15m
        });
        priceBulk.StatusCode.ShouldBe(HttpStatusCode.OK);

        var catalog = await client.GetFromJsonAsync<List<B2CCatalogItemDto>>("/api/B2CAdmin/catalog");
        var bulkRows = catalog!.Where(item => createdIds.Contains(item.StockCardId)).ToList();
        bulkRows.Count.ShouldBe(22);
        bulkRows.ShouldAllBe(item => item.CategoryId == targetCategoryId);
        bulkRows.ShouldAllBe(item => item.SalePrice == 85m);

        var export = await client.GetAsync("/api/B2CAdmin/products/export-excel");
        export.StatusCode.ShouldBe(HttpStatusCode.OK);
        var excelBytes = await export.Content.ReadAsByteArrayAsync();
        excelBytes.Length.ShouldBeGreaterThan(1000);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var first = await db.StockCards.SingleAsync(card => card.Id == createdIds[0]);
            first.CategoryId = sourceCategory.Id;
            var price = await db.ProductChannelPrices.SingleAsync(item => item.StockCardId == first.Id && item.Channel == SalesChannel.B2C);
            price.SalePrice = 50m;
            await db.SaveChangesAsync();
        }

        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(excelBytes), "file", "b2c-katalog.xlsx");
        var import = await client.PostAsync("/api/B2CAdmin/products/import-excel", content);
        import.StatusCode.ShouldBe(HttpStatusCode.OK);
        var importResult = await import.Content.ReadFromJsonAsync<ImportB2CCatalogExcelResult>();
        importResult!.UpdatedCount.ShouldBeGreaterThanOrEqualTo(22);

        var afterImport = await client.GetFromJsonAsync<List<B2CCatalogItemDto>>("/api/B2CAdmin/catalog");
        var restored = afterImport!.Where(item => createdIds.Contains(item.StockCardId)).ToList();
        restored.ShouldAllBe(item => item.CategoryId == targetCategoryId);
        restored.ShouldAllBe(item => item.SalePrice == 85m);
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
