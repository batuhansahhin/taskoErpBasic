using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Inventory.StockCards.Commands.CreateStockCard;
using Tasko.Application.Inventory.StockCards.Commands.UpdateStockCard;
using Tasko.Application.Inventory.StockCards.Queries.GetStockCardForm;
using Tasko.Application.Inventory.StockCards.Queries.GetStockCardDetail;
using Tasko.Application.Inventory.StockCards.Queries.GetStockCards;
using Tasko.Application.Parties;
using Tasko.Application.Parties.Customers.Commands.CreateCustomer;
using Tasko.Application.Parties.Suppliers.Commands.CreateSupplier;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Sales.ChannelPrices.Queries.GetChannelPrices;
using Tasko.Domain.Constants;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

public class StockCardApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task EmptyCommandReturnsBadRequest()
    {
        using var client = await LoginAsync();

        var response = await client.PostAsJsonAsync("/api/StockCards", new CreateStockCardCommand());

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task CreatingACardContinuesTheCategorySequence()
    {
        using var client = await LoginAsync();
        var form = await client.GetFromJsonAsync<StockCardFormDto>("/api/StockCards/form");
        var category = form!.Categories.Single(item => item.Code == "150.01");
        category.NextCode.ShouldBe("150.01-0002");

        var created = await client.PostAsJsonAsync("/api/StockCards", new CreateStockCardCommand
        {
            CategoryId = category.Id,
            Name = "Etanol",
            CardType = category.CardType,
            UnitCode = category.UnitCode,
            CanPurchase = category.CanPurchase,
            CanSell = category.CanSell,
            PurchaseVatRate = category.PurchaseVatRate,
            SalesVatRate = category.SalesVatRate
        });

        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = await created.Content.ReadFromJsonAsync<int>();

        var cards = await client.GetFromJsonAsync<List<StockCardListItemDto>>("/api/StockCards");
        var card = cards!.Single(item => item.Id == id);
        card.Code.ShouldBe("150.01-0002");
        card.Name.ShouldBe("Etanol");
        card.CategoryCode.ShouldBe("150.01");
        card.CardType.ShouldBe(StockCardType.RawMaterial);
        card.UnitCode.ShouldBe("KG");
        card.CanPurchase.ShouldBeTrue();
        card.CanSell.ShouldBeFalse();
        card.PurchaseVatRate.ShouldBe(20m);
    }

    [Test]
    public async Task CardKeepsPurchaseStoreAndWebPrices()
    {
        using var client = await LoginAsync();
        var form = await client.GetFromJsonAsync<StockCardFormDto>("/api/StockCards/form");
        var category = form!.Categories.Single(item => item.Code == "150.01");
        CreateStockCardCommand Command(decimal store) => new()
        {
            CategoryId = category.Id,
            Name = "Fiyatlı Kart",
            CardType = category.CardType,
            UnitCode = category.UnitCode,
            CanPurchase = category.CanPurchase,
            CanSell = category.CanSell,
            PurchaseVatRate = category.PurchaseVatRate,
            SalesVatRate = category.SalesVatRate,
            PurchasePrice = 40m,
            StorePrice = store,
            WebPrice = 95m
        };

        var negative = await client.PostAsJsonAsync("/api/StockCards", Command(-1m));
        negative.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var created = await client.PostAsJsonAsync("/api/StockCards", Command(100m));
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = await created.Content.ReadFromJsonAsync<int>();

        var card = (await client.GetFromJsonAsync<List<StockCardListItemDto>>("/api/StockCards"))!.Single(item => item.Id == id);
        card.PurchasePrice.ShouldBe(40m);
        card.StorePrice.ShouldBe(100m);
        card.WebPrice.ShouldBe(95m);

        var detail = (await client.GetFromJsonAsync<StockCardDetailDto>($"/api/StockCards/{id}"))!;
        detail.PurchasePrice.ShouldBe(40m);
        detail.StorePrice.ShouldBe(100m);
        detail.WebPrice.ShouldBe(95m);
    }

    [Test]
    public async Task ParallelCardCreationGetsDistinctSequentialCodes()
    {
        using var client = await LoginAsync();
        var form = await client.GetFromJsonAsync<StockCardFormDto>("/api/StockCards/form");
        var category = form!.Categories.Single(item => item.Code == "150.01");

        var responses = await Task.WhenAll(Enumerable.Range(1, 5).Select(index => client.PostAsJsonAsync("/api/StockCards", new CreateStockCardCommand
        {
            CategoryId = category.Id,
            Name = $"Paralel {index}",
            CardType = category.CardType,
            UnitCode = category.UnitCode,
            CanPurchase = category.CanPurchase,
            CanSell = category.CanSell,
            PurchaseVatRate = category.PurchaseVatRate,
            SalesVatRate = category.SalesVatRate
        })));
        responses.ShouldAllBe(response => response.StatusCode == HttpStatusCode.Created);

        var cards = await client.GetFromJsonAsync<List<StockCardListItemDto>>("/api/StockCards");
        cards!.Where(item => item.Name.StartsWith("Paralel ")).Select(item => item.Code).OrderBy(code => code)
            .ShouldBe(["150.01-0002", "150.01-0003", "150.01-0004", "150.01-0005", "150.01-0006"]);
    }

    [Test]
    public async Task OpeningQuantityPostsAnOpeningEntryAtThePurchasePrice()
    {
        using var client = await LoginAsync();
        var category = await GoodsCategoryAsync(client);
        var warehouseId = (await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups"))!.Warehouses[0].Id;

        var created = await client.PostAsJsonAsync("/api/StockCards", Goods(category, "Açılışlı Kart") with
        {
            PurchasePrice = 40m,
            OpeningWarehouseId = warehouseId,
            OpeningQuantity = 12m
        });

        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = await created.Content.ReadFromJsonAsync<int>();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var balance = db.StockBalances.Single(item => item.StockCardId == id && item.WarehouseId == warehouseId);
            balance.Quantity.ShouldBe(12m);
            balance.AverageUnitCost.ShouldBe(40m);
            var document = db.StockDocuments.Include(item => item.Lines)
                .Single(item => item.Lines.Any(line => line.StockCardId == id));
            document.DocumentType.ShouldBe(StockDocumentType.OpeningEntry);
            document.Status.ShouldBe(DocumentStatus.Posted);
            document.SupplierId.ShouldBeNull();
            db.SupplierLedgerEntries.Count().ShouldBe(0);
        }

        var prices = await client.GetFromJsonAsync<ChannelPriceListDto>($"/api/ChannelPrices?stockCardId={id}");
        prices!.UnitCost.ShouldBe(40m);
    }

    [Test]
    public async Task ChannelCostFallsBackToThePurchasePriceAndOpeningNeedsAWarehouse()
    {
        using var client = await LoginAsync();
        var category = await GoodsCategoryAsync(client);

        var noWarehouse = await client.PostAsJsonAsync("/api/StockCards", Goods(category, "Depo Yok") with { OpeningQuantity = 5m });
        noWarehouse.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var created = await client.PostAsJsonAsync("/api/StockCards", Goods(category, "Stoksuz Kart") with { PurchasePrice = 100m });
        var id = await created.Content.ReadFromJsonAsync<int>();
        var prices = await client.GetFromJsonAsync<ChannelPriceListDto>($"/api/ChannelPrices?stockCardId={id}");
        prices!.UnitCost.ShouldBe(100m);
    }

    [Test]
    public async Task OpeningStockNeedsTheInventoryWriteRole()
    {
        using var admin = await LoginAsync();
        var category = await GoodsCategoryAsync(admin);
        using var finance = await _factory.LoginAsAsync(Roles.Finance);

        var response = await finance.PostAsJsonAsync("/api/StockCards", Goods(category, "Yetkisiz") with
        {
            OpeningWarehouseId = 1,
            OpeningQuantity = 3m
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task CategoryChangesOnACardWithMovementsAndTheCodeStays()
    {
        using var client = await LoginAsync();
        var form = await client.GetFromJsonAsync<StockCardFormDto>("/api/StockCards/form");
        var category = form!.Categories.First(item => item.CardType == StockCardType.Commercial);
        var other = form.Categories.First(item => item.Id != category.Id);
        var warehouseId = (await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups"))!.Warehouses[0].Id;
        var created = await client.PostAsJsonAsync("/api/StockCards", Goods(category, "Kategorisi Değişen") with
        {
            OpeningWarehouseId = warehouseId,
            OpeningQuantity = 2m
        });
        var id = await created.Content.ReadFromJsonAsync<int>();
        var before = await client.GetFromJsonAsync<StockCardDetailDto>($"/api/StockCards/{id}");

        var updated = await client.PutAsJsonAsync($"/api/StockCards/{id}", new UpdateStockCardCommand
        {
            CategoryId = other.Id,
            Name = before!.Name,
            CardType = before.CardType,
            UnitCode = before.UnitCode,
            CanPurchase = before.CanPurchase,
            CanSell = before.CanSell,
            PurchaseVatRate = before.PurchaseVatRate,
            SalesVatRate = before.SalesVatRate,
            IsActive = true
        });

        updated.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var after = await client.GetFromJsonAsync<StockCardDetailDto>($"/api/StockCards/{id}");
        after!.CategoryId.ShouldBe(other.Id);
        after.Code.ShouldBe(before.Code);
    }

    private static async Task<StockCategoryOptionDto> GoodsCategoryAsync(HttpClient client)
    {
        var form = await client.GetFromJsonAsync<StockCardFormDto>("/api/StockCards/form");
        return form!.Categories.First(item => item.CardType == StockCardType.Commercial);
    }

    private static CreateStockCardCommand Goods(StockCategoryOptionDto category, string name) => new()
    {
        CategoryId = category.Id,
        Name = name,
        CardType = category.CardType,
        UnitCode = category.UnitCode,
        CanPurchase = category.CanPurchase,
        CanSell = category.CanSell,
        PurchaseVatRate = category.PurchaseVatRate,
        SalesVatRate = category.SalesVatRate
    };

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
