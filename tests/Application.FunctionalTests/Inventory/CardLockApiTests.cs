using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Inventory.StockCards.Commands.CreateStockCard;
using Tasko.Application.Inventory.StockCards.Commands.UpdateStockCard;
using Tasko.Application.Inventory.StockCards.Queries.GetStockCardDetail;
using Tasko.Application.Inventory.StockCards.Queries.GetStockCardForm;
using Tasko.Application.Inventory.StockEntries;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Parties;
using Tasko.Application.Parties.Suppliers.Commands.CreateSupplier;
using Tasko.Application.Parties.Suppliers.Commands.UpdateSupplier;
using Tasko.Application.Parties.Suppliers.Queries.GetSupplierDetail;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

public class CardLockApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task StockCardTypeLocksUntilTheDocumentIsDeleted()
    {
        using var client = await LoginAsync();
        var form = await client.GetFromJsonAsync<StockCardFormDto>("/api/StockCards/form");
        var category = form!.Categories.Single(item => item.Code == "150");
        var created = await client.PostAsJsonAsync("/api/StockCards", new CreateStockCardCommand
        {
            CategoryId = category.Id,
            Name = "Kilitli Kart",
            CardType = StockCardType.Commercial,
            UnitCode = "AD",
            CanSell = true,
            SalesVatRate = 20m,
            PurchaseVatRate = 20m
        });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = await created.Content.ReadFromJsonAsync<int>();

        var open = await client.GetFromJsonAsync<StockCardDetailDto>($"/api/StockCards/{id}");
        open!.CardTypeLocked.ShouldBeFalse();

        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var entry = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = new DateOnly(2026, 11, 16),
            WarehouseId = lookups!.Warehouses[0].Id,
            Lines = [new StockEntryLineInput { StockCardId = id, Quantity = 1, UnitCost = 5 }]
        });
        entry.StatusCode.ShouldBe(HttpStatusCode.Created);

        var locked = await client.PutAsJsonAsync($"/api/StockCards/{id}", CardUpdate(id, StockCardType.RawMaterial));
        locked.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var sameType = await client.PutAsJsonAsync($"/api/StockCards/{id}", CardUpdate(id, StockCardType.Commercial));
        sameType.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var documents = db.StockDocuments.Where(document => document.Lines.Any(line => line.StockCardId == id));
            db.StockDocuments.RemoveRange(documents);
            await db.SaveChangesAsync();
        }

        var unlocked = await client.PutAsJsonAsync($"/api/StockCards/{id}", CardUpdate(id, StockCardType.RawMaterial));
        unlocked.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task SupplierWithAReceiptCannotBeDeletedOrRecoded()
    {
        using var client = await LoginAsync();
        var created = await client.PostAsJsonAsync("/api/Suppliers", new CreateSupplierCommand
        {
            PartyKind = PartyKind.Person,
            FirstName = "Kağıtçı",
            LastName = "Usta",
            TaxNumber = "10000000146",
            Addresses = [new PartyAddressDto { City = "İstanbul", District = "Kadıköy", FreeText = "Moda Cad. 1" }]
        });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = await created.Content.ReadFromJsonAsync<int>();
        var detail = await client.GetFromJsonAsync<SupplierDetailDto>($"/api/Suppliers/{id}");
        detail!.PartyKind.ShouldBe(PartyKind.Person);
        detail.Name.ShouldBe("Kağıtçı Usta");
        var address = detail.Addresses.ShouldHaveSingleItem();
        address.IsPrimary.ShouldBeTrue();
        address.City.ShouldBe("İstanbul");
        address.District.ShouldBe("Kadıköy");
        address.FreeText.ShouldBe("Moda Cad. 1");
        detail.CodeLocked.ShouldBeFalse();

        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var entry = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = new DateOnly(2026, 11, 16),
            WarehouseId = lookups!.Warehouses[0].Id,
            SupplierId = id,
            Lines = [new StockEntryLineInput { StockCardId = lookups.StockCards[0].Id, Quantity = 1, UnitCost = 4 }]
        });
        entry.StatusCode.ShouldBe(HttpStatusCode.Created);

        var recode = await client.PutAsJsonAsync($"/api/Suppliers/{id}", SupplierUpdate(detail.Code + "9", true));
        recode.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var passive = await client.PutAsJsonAsync($"/api/Suppliers/{id}", SupplierUpdate(detail.Code, false));
        passive.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var remove = await client.DeleteAsync($"/api/Suppliers/{id}");
        remove.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var documents = db.StockDocuments.Where(document => document.SupplierId == id);
            db.StockDocuments.RemoveRange(documents);
            await db.SaveChangesAsync();
        }

        var deleted = await client.DeleteAsync($"/api/Suppliers/{id}");
        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static UpdateStockCardCommand CardUpdate(int id, StockCardType cardType) => new()
    {
        StockCardId = id,
        Name = "Kilitli Kart",
        CardType = cardType,
        UnitCode = "AD",
        CanSell = true,
        SalesVatRate = 20m,
        PurchaseVatRate = 20m,
        IsActive = true
    };

    private static UpdateSupplierCommand SupplierUpdate(string code, bool isActive) => new()
    {
        Code = code,
        PartyKind = PartyKind.Person,
        FirstName = "Kağıtçı",
        LastName = "Usta",
        TaxNumber = "10000000146",
        Addresses = [new PartyAddressDto { City = "İstanbul", District = "Kadıköy", FreeText = "Moda Cad. 1" }],
        IsActive = isActive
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
        response.EnsureSuccessStatusCode();
        return client;
    }
}
