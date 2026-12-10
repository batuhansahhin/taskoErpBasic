using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Inventory.StockAdjustments;
using Tasko.Application.Inventory.StockAdjustments.Commands.RecordReturn;
using Tasko.Application.Inventory.StockAdjustments.Commands.RecordStockCount;
using Tasko.Application.Inventory.StockAdjustments.Commands.RecordStockCountBatch;
using Tasko.Application.Inventory.StockAdjustments.Commands.RecordWaste;
using Tasko.Application.Inventory.StockAdjustments.Queries.GetStockLedger;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntries;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Parties.Customers.Commands.CreateCustomer;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

public class StockAdjustmentApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task HealthyReturnIncreasesStockDamagedReturnDoesNotAndCountMatchesBalance()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var stockCardId = lookups.StockCards[0].Id;

        var received = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = new DateOnly(2026, 11, 15),
            WarehouseId = warehouseId,
            Lines =
            [
                new Tasko.Application.Inventory.StockEntries.StockEntryLineInput
                {
                    StockCardId = stockCardId,
                    Quantity = 5m,
                    UnitCost = 10m
                }
            ]
        });
        received.StatusCode.ShouldBe(HttpStatusCode.Created);
        var receiptId = await received.Content.ReadFromJsonAsync<int>();
        (await client.PostAsync($"/api/StockEntries/{receiptId}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var customerId = await client.PostAsJsonAsync("/api/Customers", new CreateCustomerCommand { Name = "İade Müşterisi", TaxNumber = "1234567890" });
        customerId.StatusCode.ShouldBe(HttpStatusCode.Created);
        var customer = await customerId.Content.ReadFromJsonAsync<int>();

        var healthy = await client.PostAsJsonAsync("/api/StockAdjustments/returns", new RecordReturnCommand
        {
            WarehouseId = warehouseId,
            Barcode = "8690000000001",
            Quantity = 2m,
            CustomerId = customer,
            UnitPrice = 80m
        });
        healthy.StatusCode.ShouldBe(HttpStatusCode.OK);
        var healthyResult = await healthy.Content.ReadFromJsonAsync<StockMovementResultDto>();
        healthyResult!.DocumentNo.ShouldStartWith("IG-");
        healthyResult.AvailableQuantity.ShouldBe(5m);
        Balance(stockCardId, warehouseId).Quantity.ShouldBe(5m);
        (await client.PostAsync($"/api/StockEntries/{healthyResult.DocumentId}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        Balance(stockCardId, warehouseId).Quantity.ShouldBe(7m);
        Balance(stockCardId, warehouseId).AverageUnitCost.ShouldBe(10m);

        using (var scope = _factory.Services.CreateScope())
        {
            var credit = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().CustomerLedgerEntries
                .Single(entry => entry.CustomerId == customer);
            credit.EntryType.ShouldBe(CustomerLedgerEntryType.ReturnCredit);
            credit.Amount.ShouldBe(-160m);
        }

        var beforeDamaged = Balance(stockCardId, warehouseId).RowVersion;
        var damaged = await client.PostAsJsonAsync("/api/StockAdjustments/returns", new RecordReturnCommand
        {
            WarehouseId = warehouseId,
            StockCardId = stockCardId,
            Quantity = 2m,
            IsDamaged = true
        });
        damaged.StatusCode.ShouldBe(HttpStatusCode.OK);
        var damagedResult = await damaged.Content.ReadFromJsonAsync<StockMovementResultDto>();
        damagedResult!.DocumentType.ShouldBe(StockDocumentType.WasteOut);
        damagedResult.DocumentNo.ShouldStartWith("FR-");
        damagedResult.AvailableQuantity.ShouldBe(7m);
        (await client.PostAsync($"/api/StockEntries/{damagedResult.DocumentId}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        Balance(stockCardId, warehouseId).Quantity.ShouldBe(7m);
        Balance(stockCardId, warehouseId).RowVersion.ShouldBe(beforeDamaged);

        var waste = await client.PostAsJsonAsync("/api/StockAdjustments/waste", new RecordWasteCommand
        {
            WarehouseId = warehouseId,
            Barcode = "8690000000001",
            Quantity = 1m
        });
        waste.StatusCode.ShouldBe(HttpStatusCode.OK);
        var wasted = await waste.Content.ReadFromJsonAsync<StockMovementResultDto>();
        wasted!.AvailableQuantity.ShouldBe(7m);
        (await client.PostAsync($"/api/StockEntries/{wasted.DocumentId}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        Balance(stockCardId, warehouseId).Quantity.ShouldBe(6m);

        var count = await client.PostAsJsonAsync("/api/StockAdjustments/counts", new RecordStockCountCommand
        {
            WarehouseId = warehouseId,
            Barcode = "8690000000001",
            CountedQuantity = 4m
        });
        count.StatusCode.ShouldBe(HttpStatusCode.OK);
        var counted = await count.Content.ReadFromJsonAsync<StockMovementResultDto>();
        counted!.DocumentType.ShouldBe(StockDocumentType.CountDiff);
        counted.DocumentNo.ShouldStartWith("SY-");
        counted.AvailableQuantity.ShouldBe(6m);
        (await client.PostAsync($"/api/StockEntries/{counted.DocumentId}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var balance = Balance(stockCardId, warehouseId);
        balance.Quantity.ShouldBe(4m);
        balance.RowVersion.ShouldBeGreaterThan(beforeDamaged);

        var locked = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = new DateOnly(2026, 11, 15),
            WarehouseId = warehouseId,
            Lines = [new Tasko.Application.Inventory.StockEntries.StockEntryLineInput { StockCardId = stockCardId, Quantity = 1m, UnitCost = 10m }]
        });
        locked.StatusCode.ShouldBe(HttpStatusCode.Created);
        var lockedId = await locked.Content.ReadFromJsonAsync<int>();
        (await client.PostAsync($"/api/StockEntries/{lockedId}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        Balance(stockCardId, warehouseId).Quantity.ShouldBe(4m);

        var ledger = await client.GetFromJsonAsync<StockLedgerPageDto>(
            $"/api/StockLedger?documentType=CountDiff&warehouseId={warehouseId}&search=8690000000001");
        var line = ledger!.Items.Single();
        line.SignedQuantity.ShouldBe(-2m);
        line.Direction.ShouldBe(-1);
        line.UnitCost.ShouldBe(10m);
        line.Barcode.ShouldBe("8690000000001");
    }

    [Test]
    public async Task CountSurplusEntersAtInventoryCostAndKeepsAverage()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var stockCardId = lookups.StockCards[0].Id;
        var received = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = new DateOnly(2026, 11, 15),
            WarehouseId = warehouseId,
            Lines = [new Tasko.Application.Inventory.StockEntries.StockEntryLineInput { StockCardId = stockCardId, Quantity = 5m, UnitCost = 12m }]
        });
        received.StatusCode.ShouldBe(HttpStatusCode.Created);
        var receiptId = await received.Content.ReadFromJsonAsync<int>();
        (await client.PostAsync($"/api/StockEntries/{receiptId}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var count = await client.PostAsJsonAsync("/api/StockAdjustments/counts", new RecordStockCountCommand
        {
            WarehouseId = warehouseId,
            StockCardId = stockCardId,
            CountedQuantity = 8m
        });
        count.StatusCode.ShouldBe(HttpStatusCode.OK);
        var counted = await count.Content.ReadFromJsonAsync<StockMovementResultDto>();
        counted!.UnitCost.ShouldBe(12m);
        (await client.PostAsync($"/api/StockEntries/{counted.DocumentId}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var balance = Balance(stockCardId, warehouseId);
        balance.Quantity.ShouldBe(8m);
        balance.AverageUnitCost.ShouldBe(12m);
        using var scope = _factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().StockDocumentLines
            .Single(line => line.StockDocumentId == counted.DocumentId)
            .UnitCost.ShouldBe(12m);
    }

    [Test]
    public async Task CountBatchSurplusWithoutBalanceEntersAtCardPurchasePrice()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var stockCardId = lookups.StockCards[0].Id;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.StockBalances.Any(item => item.StockCardId == stockCardId && item.WarehouseId == warehouseId && item.Quantity != 0).ShouldBeFalse();
            db.StockCards.Single(card => card.Id == stockCardId).PurchasePrice = 7m;
            await db.SaveChangesAsync();
        }

        var count = await client.PostAsJsonAsync("/api/StockAdjustments/counts/batch", new RecordStockCountBatchCommand
        {
            WarehouseId = warehouseId,
            Lines = [new StockCountLineInput { StockCardId = stockCardId, CountedQuantity = 3m }]
        });
        count.StatusCode.ShouldBe(HttpStatusCode.OK, await count.Content.ReadAsStringAsync());
        var documentId = (await count.Content.ReadFromJsonAsync<List<StockMovementResultDto>>())!.Single().DocumentId;
        (await client.PostAsync($"/api/StockEntries/{documentId}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var balance = Balance(stockCardId, warehouseId);
        balance.Quantity.ShouldBe(3m);
        balance.AverageUnitCost.ShouldBe(7m);
    }

    [Test]
    public async Task CountDocumentReportsSurplusAndShortageDirection()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var (shortCard, surplusCard) = (lookups.StockCards[0], lookups.StockCards[1]);
        var entry = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = new DateOnly(2026, 12, 10),
            WarehouseId = warehouseId,
            Lines = [new Tasko.Application.Inventory.StockEntries.StockEntryLineInput { StockCardId = shortCard.Id, Quantity = 5m, UnitCost = 2m }]
        });
        var entryId = await entry.Content.ReadFromJsonAsync<int>();
        (await client.PostAsync($"/api/StockEntries/{entryId}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var count = await client.PostAsJsonAsync("/api/StockAdjustments/counts/batch", new RecordStockCountBatchCommand
        {
            WarehouseId = warehouseId,
            Lines =
            [
                new StockCountLineInput { StockCardId = shortCard.Id, CountedQuantity = 3m },
                new StockCountLineInput { StockCardId = surplusCard.Id, CountedQuantity = 4m }
            ]
        });
        count.StatusCode.ShouldBe(HttpStatusCode.OK, await count.Content.ReadAsStringAsync());
        var documentId = (await count.Content.ReadFromJsonAsync<List<StockMovementResultDto>>())!.Select(item => item.DocumentId).Distinct().Single();

        var listed = (await client.GetFromJsonAsync<List<StockEntryListItemDto>>("/api/StockEntries?documentType=CountDiff"))!.Single(item => item.Id == documentId);
        listed.InQuantity.ShouldBe(4m);
        listed.OutQuantity.ShouldBe(2m);
        var detail = await client.GetFromJsonAsync<StockEntryDetailDto>($"/api/StockEntries/{documentId}");
        detail!.Lines.Single(line => line.Code == shortCard.Code).MovementSign.ShouldBe(-1);
        detail.Lines.Single(line => line.Code == surplusCard.Code).MovementSign.ShouldBe(1);
    }

    [Test]
    public async Task CountBatchRequiresStockRole()
    {
        using var finance = await _factory.LoginAsAsync("Finance");

        var response = await finance.PostAsJsonAsync("/api/StockAdjustments/counts/batch", new RecordStockCountBatchCommand
        {
            WarehouseId = 1,
            Lines = [new StockCountLineInput { StockCardId = 1, CountedQuantity = 1m }]
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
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
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return client;
    }
}
