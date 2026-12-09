using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Inventory.StockCards.Commands.AddSalesPlace;
using Tasko.Application.Inventory.StockCards.Commands.AddSupplyPlace;
using Tasko.Application.Inventory.StockCards.Commands.CreateStockCard;
using Tasko.Application.Inventory.StockCards.Queries.GetSalesPlaces;
using Tasko.Application.Inventory.StockCards.Queries.GetStockCardForm;
using Tasko.Application.Inventory.StockCards.Queries.GetStockCardDetail;
using Tasko.Application.Inventory.StockCards.Queries.GetStockCards;
using Tasko.Application.Inventory.StockCards.Queries.GetSupplyPlaces;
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
    public async Task PlacesBindSeparateCustomerAndSupplierCards()
    {
        using var client = await LoginAsync();

        var customerForm = await client.GetFromJsonAsync<PartyFormDto>("/api/Customers/form");
        customerForm!.NextCode.ShouldBe("0000000002");
        var supplierForm = await client.GetFromJsonAsync<PartyFormDto>("/api/Suppliers/form");
        supplierForm!.NextCode.ShouldBe("0000000002");

        var createdCustomer = await client.PostAsJsonAsync("/api/Customers", new CreateCustomerCommand { Name = "Yeni Müşteri", TaxNumber = "1234567890" });
        createdCustomer.StatusCode.ShouldBe(HttpStatusCode.Created);
        var createdSupplier = await client.PostAsJsonAsync("/api/Suppliers", new CreateSupplierCommand { Name = "Yeni Tedarikçi", TaxNumber = "1234567890" });
        createdSupplier.StatusCode.ShouldBe(HttpStatusCode.Created);

        var customers = (await client.GetFromJsonAsync<List<PartyCardDto>>("/api/Customers"))!;
        var suppliers = (await client.GetFromJsonAsync<List<PartyCardDto>>("/api/Suppliers"))!;
        customers.Select(item => item.Code).ShouldBe(["0000000001", "0000000002"]);
        suppliers.Select(item => item.Code).ShouldBe(["0000000001", "0000000002"]);
        customers.ShouldNotContain(item => item.Name == "Demo Tedarikçi");
        suppliers.ShouldNotContain(item => item.Name == "Demo Müşteri");

        var seededCustomer = customers.Single(item => item.Code == "0000000001");
        var seededSupplier = suppliers.Single(item => item.Code == "0000000001");
        var cards = await client.GetFromJsonAsync<List<StockCardListItemDto>>("/api/StockCards");
        var card = cards!.Single(item => item.Code == "150.01-0001");

        var supply = await client.PostAsJsonAsync($"/api/StockCards/{card.Id}/supply-places", new AddSupplyPlaceCommand
        {
            SupplierId = seededSupplier.Id,
            SupplierStockCode = "TED-01"
        });
        supply.StatusCode.ShouldBe(HttpStatusCode.Created);


        var salesPlace = await client.PostAsJsonAsync($"/api/StockCards/{card.Id}/sales-places", new AddSalesPlaceCommand
        {
            CustomerId = seededCustomer.Id,
            CustomerStockCode = "MUS-01"
        });
        salesPlace.StatusCode.ShouldBe(HttpStatusCode.Created);


        var supplyRows = (await client.GetFromJsonAsync<List<StockSupplyPlaceDto>>($"/api/StockCards/{card.Id}/supply-places"))!;
        supplyRows.Single().SupplierName.ShouldBe("Demo Tedarikçi");
        supplyRows.Single().SupplierStockCode.ShouldBe("TED-01");

        var salesPlaceRows = (await client.GetFromJsonAsync<List<StockSalesPlaceDto>>($"/api/StockCards/{card.Id}/sales-places"))!;
        salesPlaceRows.Single().CustomerName.ShouldBe("Demo Müşteri");
        salesPlaceRows.Single().CustomerStockCode.ShouldBe("MUS-01");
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
