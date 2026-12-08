using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Inventory.Products.Queries.LookupProducts;
using Tasko.Application.Inventory.StockCategories.Queries.GetStockCategories;
using Tasko.Application.Sales.ChannelPrices.Commands.SaveChannelPrices;
using Tasko.Application.Sales.ChannelPrices.Queries.GetChannelPrices;
using Tasko.Domain.Enums;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Tasko.ApiTests;

public class ProductCatalogApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task LookupFiltersGiftCatalogAndChannelPricesRoundTrip()
    {
        using var client = await LoginAsync();

        var categories = (await client.GetFromJsonAsync<List<StockCategoryListItemDto>>("/api/categories"))!;
        var cups = categories.Single(item => item.Code == "KUP");
        cups.Name.ShouldBe("Kupalar");
        cups.DefaultVatRate.ShouldBe(20m);
        cups.DefaultPackagingCost.ShouldBe(2.5m);
        cups.DefaultCommissionRate.ShouldBe(15m);

        var bears = await client.GetFromJsonAsync<List<ProductLookupDto>>("/api/products/lookup?search=Ayıcık&type=Variant");
        bears!.Count.ShouldBe(2);
        bears.ShouldAllBe(item => item.ProductType == "Variant");

        var setCategoryId = categories.Single(item => item.Code == "SET").Id;
        var sets = await client.GetFromJsonAsync<List<ProductLookupDto>>($"/api/products/lookup?search=Sevgililer&categoryId={setCategoryId}&type=Bundle");
        var set = sets!.Single();
        set.Name.ShouldBe("Sevgililer Günü Seti");
        set.EffectiveUnitCost.ShouldBe(20m);

        var prices = await client.GetFromJsonAsync<ChannelPriceListDto>($"/api/products/{set.Id}/channel-prices");
        prices!.UnitCost.ShouldBe(20m);
        prices.Channels.Count.ShouldBe(4);
        prices.Channels.Single(row => row.Channel == SalesChannel.Store).SalePrice.ShouldBe(99.90m);
        var trendyol = prices.Channels.Single(row => row.Channel == SalesChannel.Trendyol);
        trendyol.PackagingCost.ShouldBe(5m);
        trendyol.CommissionRate.ShouldBe(12m);
        trendyol.VatRate.ShouldBe(20m);

        var cup = (await client.GetFromJsonAsync<List<ProductLookupDto>>("/api/products/lookup?search=8690000001101"))!.Single();
        var cupPrices = await client.GetFromJsonAsync<ChannelPriceListDto>($"/api/products/{cup.Id}/channel-prices");
        var updated = cupPrices!.Channels.Select(row => new ChannelPriceInput
        {
            Channel = row.Channel,
            SalePrice = row.Channel == SalesChannel.Store ? 139.90m : row.SalePrice,
            VatRate = row.VatRate,
            CommissionRate = row.CommissionRate,
            OutgoingShippingCost = row.OutgoingShippingCost,
            ReturnShippingCost = row.ReturnShippingCost,
            ExtraLogisticsFee = row.ExtraLogisticsFee,
            PackagingCost = row.PackagingCost,
            PlatformServiceFee = row.PlatformServiceFee,
            WithholdingTaxRate = row.WithholdingTaxRate,
            AdCostRate = row.AdCostRate,
            EstimatedReturnRate = row.EstimatedReturnRate,
            DamageLossRate = row.DamageLossRate,
            IsActive = row.IsActive
        }).ToList();

        var saved = await client.PutAsJsonAsync($"/api/products/{cup.Id}/channel-prices", new SaveChannelPricesCommand { Channels = updated });
        saved.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var reread = await client.GetFromJsonAsync<ChannelPriceListDto>($"/api/products/{cup.Id}/channel-prices");
        reread!.Channels.Single(row => row.Channel == SalesChannel.Store).SalePrice.ShouldBe(139.90m);
    }

    [Test]
    public async Task HierarchicalCategoryDefaultsFlowIntoStockCardFormAndDetailFieldsPersist()
    {
        using var client = await LoginAsync();

        var parentResp = await client.PostAsJsonAsync("/api/StockCategories", new
        {
            code = "250",
            name = "Özel Hammaddeler",
            cardType = "RawMaterial",
            unitCode = "AD",
            canPurchase = true,
            canSell = false,
            purchaseVatRate = 10m,
            salesVatRate = 20m,
            defaultVatRate = 20m
        });
        parentResp.StatusCode.ShouldBe(HttpStatusCode.Created, await parentResp.Content.ReadAsStringAsync());
        var parentId = await parentResp.Content.ReadFromJsonAsync<int>();

        var childResp = await client.PostAsJsonAsync("/api/StockCategories", new
        {
            code = "250.01",
            name = "Kimyasal Hammaddeler",
            parentCategoryId = parentId,
            defaultVatRate = 10m
        });
        childResp.StatusCode.ShouldBe(HttpStatusCode.Created, await childResp.Content.ReadAsStringAsync());
        var childId = await childResp.Content.ReadFromJsonAsync<int>();

        var form = await client.GetFromJsonAsync<Tasko.Application.Inventory.StockCards.Queries.GetStockCardForm.StockCardFormDto>("/api/StockCards/form");
        var childOption = form!.Categories.Single(item => item.Id == childId);
        childOption.CardType.ShouldBe(Tasko.Domain.Enums.StockCardType.RawMaterial);
        childOption.CanPurchase.ShouldBeTrue();
        childOption.CanSell.ShouldBeFalse();
        childOption.NextCode.ShouldBe("250.01-0001");

        var created = await client.PostAsJsonAsync("/api/StockCards", new
        {
            categoryId = childId,
            name = "Etanol",
            cardType = childOption.CardType,
            unitCode = childOption.UnitCode,
            canPurchase = childOption.CanPurchase,
            canSell = childOption.CanSell,
            purchaseVatRate = 10m,
            salesVatRate = 20m,
            criticalStockLevel = 5m,
            maxStockLevel = 100m,
            description = "Laboratuvar sınıfı",
            purchaseUnitPrice = 42.5m,
            purchaseDiscountRate = 5m,
            salesDiscountRate = 2.5m
        });
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var cardId = await created.Content.ReadFromJsonAsync<int>();

        var detail = await client.GetFromJsonAsync<Tasko.Application.Inventory.StockCards.Queries.GetStockCardDetail.StockCardDetailDto>($"/api/StockCards/{cardId}");
        detail!.Code.ShouldBe("250.01-0001");
        detail.Description.ShouldBe("Laboratuvar sınıfı");
        detail.CriticalStockLevel.ShouldBe(5m);
        detail.MaxStockLevel.ShouldBe(100m);
        detail.PurchaseUnitPrice.ShouldBe(42.5m);
        detail.PurchaseDiscountRate.ShouldBe(5m);
        detail.SalesDiscountRate.ShouldBe(2.5m);
        detail.PurchaseVatRate.ShouldBe(10m);
        detail.SalesVatRate.ShouldBe(20m);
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

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new Exception($"Login failed: {(int)response.StatusCode} {body}");
        }

        return client;
    }
}
