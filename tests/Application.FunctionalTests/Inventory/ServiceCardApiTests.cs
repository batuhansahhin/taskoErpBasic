using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Inventory;
using Tasko.Application.Inventory.StockCards.Commands.CreateStockCard;
using Tasko.Application.Inventory.StockCards.Queries.GetStockCardForm;
using Tasko.Application.Inventory.StockEntries;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

/// <summary>Sprint 2.8: hizmet kartı stok tutmaz; stok fişine eklenmez, satışta stok bakiyesi oluşmaz.</summary>
public class ServiceCardApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task ServiceCardCannotBeAddedToStockEntry()
    {
        using var client = await _factory.LoginAsAsync("StockClerk");
        var serviceId = await CreateServiceAsync(client);
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        lookups!.StockCards.ShouldNotContain(card => card.Id == serviceId);

        var response = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = new DateOnly(2026, 12, 9),
            WarehouseId = lookups.Warehouses[0].Id,
            Lines = [new StockEntryLineInput { StockCardId = serviceId, Quantity = 1m, UnitCost = 10m }]
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldContain("Hizmet kartı stok fişine eklenemez.");
    }

    [Test]
    public async Task ServiceCardCannotBeBundle()
    {
        using var client = await _factory.LoginAsAsync("StockClerk");
        var command = await ServiceCommandAsync(client);

        var response = await client.PostAsJsonAsync("/api/StockCards", command with { IsBundle = true });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task SellingServiceCreatesNoStockBalance()
    {
        using var client = await _factory.LoginAsAsync("StockClerk");
        var serviceId = await CreateServiceAsync(client);
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var posting = scope.ServiceProvider.GetRequiredService<IStockPostingService>();
        var companyId = db.StockCards.Single(card => card.Id == serviceId).CompanyId;
        var document = StockDocument.CreateDraft(companyId, StockDocumentType.MarketplaceSale, "HZ-1", new DateOnly(2026, 12, 9), warehouseId, "Göz muayenesi");
        document.AddLine(serviceId, 2m, 0m, unitPrice: 150m);
        db.StockDocuments.Add(document);
        await db.SaveChangesAsync();

        await posting.PostAsync(document, CancellationToken.None);
        await db.SaveChangesAsync();

        db.StockBalances.Any(balance => balance.StockCardId == serviceId).ShouldBeFalse();
        db.StockLedgerEntries.Any(entry => entry.StockCardId == serviceId).ShouldBeFalse();
        db.StockDocumentLines.Single(line => line.StockCardId == serviceId).UnitPrice.ShouldBe(150m);
    }

    [Test]
    public async Task ServiceCardCreationRequiresStockRole()
    {
        using var stockClerk = await _factory.LoginAsAsync("StockClerk");
        var command = await ServiceCommandAsync(stockClerk);
        using var b2c = await _factory.LoginAsAsync("B2CManager");

        var response = await b2c.PostAsJsonAsync("/api/StockCards", command);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static async Task<CreateStockCardCommand> ServiceCommandAsync(HttpClient client)
    {
        var form = await client.GetFromJsonAsync<StockCardFormDto>("/api/StockCards/form");
        var category = form!.Categories.First(item => item.CanSell);
        return new CreateStockCardCommand
        {
            CategoryId = category.Id,
            Name = "Göz Muayenesi",
            CardType = StockCardType.Service,
            UnitCode = "AD",
            CanPurchase = false,
            CanSell = true,
            PurchaseVatRate = 20m,
            SalesVatRate = 20m,
            CriticalStockLevel = 5m,
            StorePrice = 150m
        };
    }

    private static async Task<int> CreateServiceAsync(HttpClient client)
    {
        var created = await client.PostAsJsonAsync("/api/StockCards", await ServiceCommandAsync(client));
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        return await created.Content.ReadFromJsonAsync<int>();
    }
}
