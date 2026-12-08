using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Inventory.StockAdjustments;
using Tasko.Application.Inventory.StockAdjustments.Commands.RecordStockCountBatch;
using Tasko.Application.Inventory.StockCategories.Commands.CreateStockCategory;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Inventory.Warehouses;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

public class WarehouseTransferApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task WarehouseCrudAndTransferMovesBalanceBetweenWarehouses()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var sourceId = lookups!.Warehouses[0].Id;
        var stockCardId = lookups.StockCards[0].Id;

        var createdWarehouse = await client.PostAsJsonAsync("/api/Warehouses", new SaveWarehouseCommand
        {
            Code = "D2",
            Name = "İkinci Depo"
        });
        createdWarehouse.StatusCode.ShouldBe(HttpStatusCode.Created);
        var target = await createdWarehouse.Content.ReadFromJsonAsync<WarehouseDto>();
        target!.Id.ShouldBeGreaterThan(0);

        var listed = await client.GetFromJsonAsync<List<WarehouseDto>>("/api/Warehouses");
        listed!.Any(item => item.Id == target.Id).ShouldBeTrue();

        var receipt = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = new DateOnly(2026, 11, 16),
            WarehouseId = sourceId,
            Lines =
            [
                new Tasko.Application.Inventory.StockEntries.StockEntryLineInput
                {
                    StockCardId = stockCardId,
                    Quantity = 10m,
                    UnitCost = 5m
                }
            ]
        });
        receipt.StatusCode.ShouldBe(HttpStatusCode.Created);
        var receiptId = await receipt.Content.ReadFromJsonAsync<int>();
        (await client.PostAsync($"/api/StockEntries/{receiptId}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        Balance(stockCardId, sourceId).Quantity.ShouldBe(10m);

        var transfer = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.Transfer,
            DocumentDate = new DateOnly(2026, 11, 16),
            WarehouseId = sourceId,
            TargetWarehouseId = target.Id,
            Lines =
            [
                new Tasko.Application.Inventory.StockEntries.StockEntryLineInput
                {
                    StockCardId = stockCardId,
                    Quantity = 4m,
                    UnitCost = 0m
                }
            ]
        });
        transfer.StatusCode.ShouldBe(HttpStatusCode.Created);
        var transferId = await transfer.Content.ReadFromJsonAsync<int>();
        (await client.PostAsync($"/api/StockEntries/{transferId}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        Balance(stockCardId, sourceId).Quantity.ShouldBe(6m);
        Balance(stockCardId, target.Id).Quantity.ShouldBe(4m);

        var deleteUsed = await client.DeleteAsync($"/api/Warehouses/{target.Id}");
        deleteUsed.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task CountBatchCreatesDraftsAndCategoryDeleteIsGuarded()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var stockCardId = lookups.StockCards[0].Id;

        var receipt = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = new DateOnly(2026, 11, 16),
            WarehouseId = warehouseId,
            Lines =
            [
                new Tasko.Application.Inventory.StockEntries.StockEntryLineInput
                {
                    StockCardId = stockCardId,
                    Quantity = 5m,
                    UnitCost = 8m
                }
            ]
        });
        var receiptId = await receipt.Content.ReadFromJsonAsync<int>();
        (await client.PostAsync($"/api/StockEntries/{receiptId}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var batch = await client.PostAsJsonAsync("/api/StockAdjustments/counts/batch", new RecordStockCountBatchCommand
        {
            WarehouseId = warehouseId,
            Lines =
            [
                new StockCountLineInput { StockCardId = stockCardId, CountedQuantity = 3m }
            ]
        });
        batch.StatusCode.ShouldBe(HttpStatusCode.OK);
        var results = await batch.Content.ReadFromJsonAsync<List<StockMovementResultDto>>();
        results!.Count.ShouldBe(1);
        results[0].DocumentNo.ShouldStartWith("SY-");
        Balance(stockCardId, warehouseId).Quantity.ShouldBe(5m);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var draft = db.StockDocuments.Include(doc => doc.Lines).Single(doc => doc.Id == results[0].DocumentId);
            draft.Lines.Count.ShouldBe(1);
            draft.Lines[0].MovementSign.ShouldBe(-1);
        }

        (await client.PostAsync($"/api/StockEntries/{results[0].DocumentId}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        Balance(stockCardId, warehouseId).Quantity.ShouldBe(3m);

        var category = await client.PostAsJsonAsync("/api/StockCategories", new CreateStockCategoryCommand
        {
            Code = "TMPS3",
            Name = "Geçici",
            DefaultVatRate = 20
        });
        category.StatusCode.ShouldBe(HttpStatusCode.Created);
        var categoryId = await category.Content.ReadFromJsonAsync<int>();

        var deleted = await client.DeleteAsync($"/api/StockCategories/{categoryId}");
        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var usedCategoryId = db.StockCards.Where(card => card.Id == stockCardId).Select(card => card.CategoryId).Single();
            var blocked = await client.DeleteAsync($"/api/StockCategories/{usedCategoryId}");
            blocked.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }
    }

    private Tasko.Domain.Entities.StockBalance Balance(int stockCardId, int warehouseId)
    {
        using var scope = _factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().StockBalances
            .Single(item => item.StockCardId == stockCardId && item.WarehouseId == warehouseId);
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
