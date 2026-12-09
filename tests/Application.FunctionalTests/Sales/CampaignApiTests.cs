using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Inventory.StockCards.Commands.UpdateStockCard;
using Tasko.Application.Inventory.StockCards.Queries.GetStockCardDetail;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Sales.Campaigns.Commands.SaveCampaign;
using Tasko.Application.Sales.ChannelPrices.Commands.SaveChannelPrices;
using Tasko.Application.Sales.Storefront.Commands.SaveStorefrontPrice;
using Tasko.Application.Sales.Storefront.Commands.UpdateB2CSettings;
using Tasko.Application.Sales.Storefront.Queries.GetStorefrontCatalog;
using Tasko.Domain.Enums;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Tasko.ApiTests;

public class CampaignApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task B2CCampaignLowersStorefrontPriceAndPosScopeIsRejectedAndBestDiscountWins()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var card = lookups!.StockCards.Single(item => item.Code == "000-0001");
        await Receive(client, lookups.Warehouses[0].Id, card.Id, 20m, 10m);
        await Publish(client, card.Id, "kampanya-vitrin");
        (await client.PutAsJsonAsync($"/api/products/{card.Id}/channel-prices", new SaveChannelPricesCommand
        {
            Channels =
            [
                new ChannelPriceInput { Channel = SalesChannel.Store, SalePrice = 100m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Trendyol, SalePrice = 110m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Hepsiburada, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Ciceksepeti, VatRate = 20m }
            ]
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.PutAsJsonAsync($"/api/StockCards/{card.Id}/storefront-price", new SaveStorefrontPriceCommand { SalePrice = 100m }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.PutAsJsonAsync("/api/B2CAdmin/settings", new UpdateB2CSettingsCommand
        {
            HideUncategorizedProducts = false,
            HideOutOfStockProducts = true
        })).StatusCode.ShouldBe(HttpStatusCode.OK);

        var now = DateTimeOffset.UtcNow;
        // Sprint 2.7: POS kapsam dışı; eski PosOnly (2) değeri artık kabul edilmez.
        var posOnly = await client.PostAsJsonAsync("/api/Campaigns", new SaveCampaignCommand
        {
            Name = "POS İndirim",
            ChannelScope = (CampaignChannelScope)2,
            DiscountType = CampaignDiscountType.Percentage,
            DiscountValue = 50m,
            TargetMode = CampaignTargetMode.SelectedProducts,
            StartsAt = now.AddHours(-1),
            EndsAt = now.AddDays(7),
            IsActive = true,
            Targets = [new CampaignTargetInput { StockCardId = card.Id }]
        });
        posOnly.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        using var anon = _factory.CreateClient();
        var before = (await anon.GetFromJsonAsync<List<StorefrontProductDto>>("/api/storefront/products"))!
            .Single(item => item.Slug == "kampanya-vitrin");
        before.SalePrice.ShouldBe(100m);

        var weak = await client.PostAsJsonAsync("/api/Campaigns", new SaveCampaignCommand
        {
            Name = "Zayıf B2C",
            ChannelScope = CampaignChannelScope.B2COnly,
            DiscountType = CampaignDiscountType.Percentage,
            DiscountValue = 10m,
            TargetMode = CampaignTargetMode.SelectedProducts,
            StartsAt = now.AddHours(-1),
            EndsAt = now.AddDays(7),
            IsActive = true,
            Targets = [new CampaignTargetInput { StockCardId = card.Id }]
        });
        weak.StatusCode.ShouldBe(HttpStatusCode.Created, await weak.Content.ReadAsStringAsync());

        var strong = await client.PostAsJsonAsync("/api/Campaigns", new SaveCampaignCommand
        {
            Name = "Elde Kalan Stok Fırsatı",
            ChannelScope = CampaignChannelScope.B2COnly,
            DiscountType = CampaignDiscountType.Percentage,
            DiscountValue = 30m,
            TargetMode = CampaignTargetMode.SelectedProducts,
            StartsAt = now.AddHours(-1),
            EndsAt = now.AddDays(7),
            IsActive = true,
            Targets = [new CampaignTargetInput { StockCardId = card.Id }]
        });
        strong.StatusCode.ShouldBe(HttpStatusCode.Created, await strong.Content.ReadAsStringAsync());

        var after = (await anon.GetFromJsonAsync<List<StorefrontProductDto>>("/api/storefront/products"))!
            .Single(item => item.Slug == "kampanya-vitrin");
        after.SalePrice.ShouldBe(70m);
        after.CompareAtPrice.ShouldBe(100m);
        after.CampaignName.ShouldBe("Elde Kalan Stok Fırsatı");
    }

    private async Task Publish(HttpClient client, int stockCardId, string slug)
    {
        var detail = await client.GetFromJsonAsync<StockCardDetailDto>($"/api/StockCards/{stockCardId}");
        var published = await client.PutAsJsonAsync($"/api/StockCards/{stockCardId}", new UpdateStockCardCommand
        {
            Name = detail!.Name,
            Barcode = detail.Barcode,
            ExtraBarcodes = detail.ExtraBarcodes.ToList(),
            ParentProductId = detail.ParentProductId,
            Color = detail.Color,
            Size = detail.Size,
            IsBundle = detail.IsBundle,
            Components = detail.Components.Select(item => new Tasko.Application.Inventory.StockCards.Commands.CreateStockCard.BundleComponentInput
            {
                StockCardId = item.StockCardId,
                Quantity = item.Quantity
            }).ToList(),
            CardType = detail.CardType,
            UnitCode = detail.UnitCode,
            CanPurchase = detail.CanPurchase,
            CanSell = detail.CanSell,
            PurchaseVatRate = detail.VatRate,
            SalesVatRate = detail.VatRate,
            CriticalStockLevel = detail.CriticalStockLevel,
            PreferredSupplierId = detail.PreferredSupplierId,
            SupplierProductCode = detail.SupplierProductCode,
            IsActive = detail.IsActive,
            PurchasePrice = detail.PurchasePrice,
            StorePrice = detail.StorePrice,
            WebPrice = detail.WebPrice,
            DealerPrice = detail.DealerPrice,
            Slug = slug,
            WebDescription = "Kampanya",
            IsPublishedOnB2C = true
        });
        published.StatusCode.ShouldBe(HttpStatusCode.NoContent, await published.Content.ReadAsStringAsync());
    }

    private static async Task Receive(HttpClient client, int warehouseId, int stockCardId, decimal quantity, decimal unitCost)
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
                    Quantity = quantity,
                    UnitCost = unitCost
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
}
