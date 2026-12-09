using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Inventory.StockCards.Commands.CreateStockCard;
using Tasko.Application.Inventory.StockCards.Queries.GetStockCardForm;
using Tasko.Application.Inventory.StockCards.Queries.GetStockCardDetail;
using Tasko.Application.Inventory.StockCards.Queries.GetStockCards;
using Tasko.Application.Parties;
using Tasko.Application.Parties.Customers.Commands.CreateCustomer;
using Tasko.Application.Parties.Suppliers.Commands.CreateSupplier;
using Tasko.Domain.Enums;
using Microsoft.AspNetCore.Mvc.Testing;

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
    public async Task CardKeepsPurchaseStoreWebAndDealerPrices()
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
            WebPrice = 95m,
            DealerPrice = 70m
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
        card.DealerPrice.ShouldBe(70m);

        var detail = (await client.GetFromJsonAsync<StockCardDetailDto>($"/api/StockCards/{id}"))!;
        detail.PurchasePrice.ShouldBe(40m);
        detail.StorePrice.ShouldBe(100m);
        detail.WebPrice.ShouldBe(95m);
        detail.DealerPrice.ShouldBe(70m);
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
