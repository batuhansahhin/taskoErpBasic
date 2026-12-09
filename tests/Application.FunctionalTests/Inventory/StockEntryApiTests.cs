using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Tasko.Application.Inventory.StockEntries.Commands.ImportOpeningStock;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntries;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Parties.Suppliers.Commands.CreateSupplier;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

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
                new Tasko.Application.Inventory.StockEntries.StockEntryLineInput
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

        var posted = await client.PostAsync($"/api/StockEntries/{id}/post", content: null);
        posted.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var after = await ListAsync(client);
        var row = after.Single(item => item.Id == id);
        row.Status.ShouldBe(DocumentStatus.Posted);
        row.DocumentNo.ShouldStartWith("MG-");
        row.PostedStockQuantity.ShouldBe(5m);

        using var scope = _factory.Services.CreateScope();
        var balances = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().StockBalances;
        var balance = balances.Single(item => item.StockCardId == stockCardId && item.WarehouseId == warehouseId);
        balance.Quantity.ShouldBe(5m);
        balance.AverageUnitCost.ShouldBe(10m);
        balance.RowVersion.ShouldBe(1);
    }

    [Test]
    public async Task ManualEntryWithoutUnitCostUsesCardPurchasePrice()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var stockCardId = lookups.StockCards[0].Id;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.StockCards.Single(card => card.Id == stockCardId).PurchasePrice = 12.5m;
            await db.SaveChangesAsync();
        }

        var refreshed = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        refreshed!.StockCards.Single(card => card.Id == stockCardId).PurchasePrice.ShouldBe(12.5m);

        var created = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = new DateOnly(2026, 11, 14),
            WarehouseId = warehouseId,
            Lines =
            [
                new Tasko.Application.Inventory.StockEntries.StockEntryLineInput { StockCardId = stockCardId, Quantity = 2m }
            ]
        });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = await created.Content.ReadFromJsonAsync<int>();

        using var check = _factory.Services.CreateScope();
        check.ServiceProvider.GetRequiredService<ApplicationDbContext>().StockDocumentLines
            .Single(line => line.StockDocumentId == id).UnitCost.ShouldBe(12.5m);
    }

    [Test]
    public async Task ManualEntryWithSupplierPostsPayableEqualToLineTotal()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var supplier = await client.PostAsJsonAsync("/api/Suppliers", new CreateSupplierCommand { Name = "Sprint3 Tedarikçi", TaxNumber = "1234567890" });
        supplier.StatusCode.ShouldBe(HttpStatusCode.Created);
        var supplierId = await supplier.Content.ReadFromJsonAsync<int>();

        var created = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = new DateOnly(2026, 12, 9),
            WarehouseId = lookups!.Warehouses[0].Id,
            SupplierId = supplierId,
            Lines =
            [
                new Tasko.Application.Inventory.StockEntries.StockEntryLineInput { StockCardId = lookups.StockCards[0].Id, Quantity = 2m, UnitCost = 10m },
                new Tasko.Application.Inventory.StockEntries.StockEntryLineInput { StockCardId = lookups.StockCards[1].Id, Quantity = 3m, UnitCost = 5m }
            ]
        });
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var id = await created.Content.ReadFromJsonAsync<int>();

        using (var draft = _factory.Services.CreateScope())
        {
            draft.ServiceProvider.GetRequiredService<ApplicationDbContext>().SupplierLedgerEntries
                .Any(entry => entry.SupplierId == supplierId).ShouldBeFalse();
        }

        (await client.PostAsync($"/api/StockEntries/{id}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var scope = _factory.Services.CreateScope();
        var entry = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().SupplierLedgerEntries
            .Single(item => item.SupplierId == supplierId);
        entry.EntryType.ShouldBe(SupplierLedgerEntryType.PurchasePayable);
        entry.Amount.ShouldBe(35m);
        entry.StockDocumentId.ShouldBe(id);
    }

    [Test]
    public async Task ManualEntryFallsBackToLastPurchaseCostWhenCardHasNoPurchasePrice()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var stockCardId = lookups.StockCards[0].Id;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.StockCards.Single(card => card.Id == stockCardId).PurchasePrice = 0m;
            await db.SaveChangesAsync();
        }

        async Task<int> EntryAsync(decimal unitCost)
        {
            var created = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
            {
                DocumentType = StockDocumentType.ManualEntry,
                DocumentDate = new DateOnly(2026, 12, 9),
                WarehouseId = warehouseId,
                Lines = [new Tasko.Application.Inventory.StockEntries.StockEntryLineInput { StockCardId = stockCardId, Quantity = 1m, UnitCost = unitCost }]
            });
            created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
            return await created.Content.ReadFromJsonAsync<int>();
        }

        var first = await EntryAsync(9m);
        (await client.PostAsync($"/api/StockEntries/{first}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var unposted = await EntryAsync(99m);
        var second = await EntryAsync(0m);

        using var check = _factory.Services.CreateScope();
        var lines = check.ServiceProvider.GetRequiredService<ApplicationDbContext>().StockDocumentLines;
        lines.Single(line => line.StockDocumentId == second).UnitCost.ShouldBe(9m);
        lines.Single(line => line.StockDocumentId == unposted).UnitCost.ShouldBe(99m);
    }

    [Test]
    public async Task StockEntriesRequireStockRole()
    {
        using var finance = await _factory.LoginAsAsync("Finance");

        var response = await finance.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = new DateOnly(2026, 12, 9),
            WarehouseId = 1,
            Lines = [new Tasko.Application.Inventory.StockEntries.StockEntryLineInput { StockCardId = 1, Quantity = 1m, UnitCost = 1m }]
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task OpeningExcelCreatesDraftAndDoesNotIncreaseStockUntilPost()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var card = lookups.StockCards[0];

        var template = await client.GetAsync("/api/StockEntries/opening-template");
        template.StatusCode.ShouldBe(HttpStatusCode.OK);
        using (var workbook = new XLWorkbook(await template.Content.ReadAsStreamAsync()))
        {
            workbook.Worksheets.Count.ShouldBe(1);
            workbook.Worksheet("Devir").Cell(1, 1).GetString().ShouldBe("Barkod");
            workbook.Worksheet("Devir").Cell(1, 3).GetString().ShouldBe("BirimMaliyet");
            workbook.Worksheet("Devir").Cell(3, 1).GetString().ShouldNotBeNullOrWhiteSpace();
        }

        using var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(Workbook(card.Barcode!));
        file.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        content.Add(file, "file", "devir.xlsx");
        var imported = await client.PostAsync($"/api/StockEntries/opening-import?warehouseId={warehouseId}&documentDate=2026-11-01&dryRun=false", content);
        imported.StatusCode.ShouldBe(HttpStatusCode.OK, await imported.Content.ReadAsStringAsync());
        var result = await imported.Content.ReadFromJsonAsync<OpeningStockImportDto>();
        result!.DocumentNo.ShouldStartWith("DV-");
        result.Rows.Single(row => row.Barcode == "YOK").IsValid.ShouldBeFalse();
        result.Rows.Single(row => row.Barcode == card.Barcode).IsValid.ShouldBeTrue();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.StockBalances.Any(item => item.StockCardId == card.Id && item.WarehouseId == warehouseId && item.Quantity > 0).ShouldBeFalse();
            db.StockDocuments.Single(item => item.DocumentType == StockDocumentType.OpeningEntry).Status.ShouldBe(DocumentStatus.Draft);
        }

        (await client.PostAsync($"/api/StockEntries/{result.DocumentId}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.StockBalances.Single(item => item.StockCardId == card.Id && item.WarehouseId == warehouseId).Quantity.ShouldBe(3m);
        }
    }

    private static byte[] Workbook(string barcode)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Devir");
        sheet.Cell(1, 1).Value = "Barkod";
        sheet.Cell(1, 2).Value = "Adet";
        sheet.Cell(1, 3).Value = "BirimMaliyet";
        sheet.Cell(2, 1).Value = "YOK";
        sheet.Cell(2, 2).Value = 1;
        sheet.Cell(2, 3).Value = 5;
        sheet.Cell(3, 1).Value = barcode;
        sheet.Cell(3, 2).Value = 3;
        sheet.Cell(3, 3).Value = 9;
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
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

    private static async Task<List<StockEntryListItemDto>> ListAsync(HttpClient client, string documentType = "ManualEntry")
    {
        var items = await client.GetFromJsonAsync<List<StockEntryListItemDto>>(
            $"/api/StockEntries?documentType={documentType}");

        return items ?? [];
    }

    [Test]
    public async Task ExtendedInAndOutStockEntriesAssignSeriesAndUpdateBalances()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses.First().Id;
        var cardId = lookups.StockCards.First().Id;

        var inResp = await client.PostAsJsonAsync("/api/StockEntries", new
        {
            documentType = "OtherIn",
            documentDate = "2026-12-08",
            warehouseId,
            description = "Diğer giriş testi",
            lines = new[] { new { stockCardId = cardId, quantity = 10m, unitCost = 25m } }
        });
        inResp.StatusCode.ShouldBe(HttpStatusCode.Created, await inResp.Content.ReadAsStringAsync());
        var inId = await inResp.Content.ReadFromJsonAsync<int>();
        (await client.PostAsync($"/api/StockEntries/{inId}/post", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var inList = await ListAsync(client, "OtherIn");
        inList.Single(item => item.Id == inId).DocumentNo.ShouldStartWith("DG-");

        foreach (var (docType, prefix) in new[] { ("ManualOut", "MC-"), ("InternalConsumption", "SR-"), ("OtherOut", "DC-") })
        {
            var outResp = await client.PostAsJsonAsync("/api/StockEntries", new
            {
                documentType = docType,
                documentDate = "2026-12-08",
                warehouseId,
                description = $"{docType} testi",
                lines = new[] { new { stockCardId = cardId, quantity = 2m, unitCost = 25m } }
            });
            outResp.StatusCode.ShouldBe(HttpStatusCode.Created, await outResp.Content.ReadAsStringAsync());
            var outId = await outResp.Content.ReadFromJsonAsync<int>();
            (await client.PostAsync($"/api/StockEntries/{outId}/post", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

            var outList = await ListAsync(client, docType);
            outList.Single(item => item.Id == outId).DocumentNo.ShouldStartWith(prefix);
        }
    }
}
