using System.Net;
using System.Net.Http.Json;
using ErpLite.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using ErpLite.Application.Inventory.StockEntries.Queries.GetStockEntries;
using ErpLite.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using ErpLite.Domain.Enums;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ErpLite.ApiTests;

public class StockEntryApiTests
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

        var response = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand());

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task PostingManualEntryIncreasesStockAndDoesNotTouchCurrentAccount()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var stockCardId = lookups.StockCards[0].Id;

        var created = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = new DateOnly(2026, 11, 14),
            WarehouseId = warehouseId,
            Description = "Açılış",
            Lines =
            [
                new ErpLite.Application.Inventory.StockEntries.StockEntryLineInput
                {
                    StockCardId = stockCardId,
                    Quantity = 5m,
                    UnitCost = 10m
                }
            ]
        });

        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = await created.Content.ReadFromJsonAsync<int>();

        var before = await ListAsync(client);
        var draft = before.Single(item => item.Id == id);
        draft.Status.ShouldBe(DocumentStatus.Draft);
        draft.PostedStockQuantity.ShouldBe(0m);
        draft.CurrentAccountEntryCount.ShouldBe(0);

        var posted = await client.PostAsync($"/api/StockEntries/{id}/post", content: null);
        posted.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var after = await ListAsync(client);
        var row = after.Single(item => item.Id == id);
        row.Status.ShouldBe(DocumentStatus.Posted);
        row.DocumentNo.ShouldStartWith("MG-");
        row.PostedStockQuantity.ShouldBe(5m);
        row.CurrentAccountEntryCount.ShouldBe(0);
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

    private static async Task<List<StockEntryListItemDto>> ListAsync(HttpClient client)
    {
        var items = await client.GetFromJsonAsync<List<StockEntryListItemDto>>(
            "/api/StockEntries?documentType=ManualEntry");

        return items ?? [];
    }
}
