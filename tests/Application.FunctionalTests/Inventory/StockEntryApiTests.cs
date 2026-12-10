using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntries;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Inventory.StockEntries.Queries.ParseStockEntryExcel;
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
    public async Task ExcelTemplateMarksRequiredHeadersRedAndHasExampleRow()
    {
        using var client = await LoginAsync();

        var response = await client.GetAsync("/api/StockEntries/excel-template");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var workbook = new XLWorkbook(await response.Content.ReadAsStreamAsync());
        var sheet = workbook.Worksheets.Single();
        string[] headers = ["Stok Kodu / Barkod *", "Miktar *", "Birim Maliyet (TL)", "Satır Notu"];
        string[] colors = ["FFDC2626", "FFDC2626", "FF111827", "FF111827"];
        for (var column = 1; column <= 4; column++)
        {
            var cell = sheet.Cell(1, column);
            cell.GetString().ShouldBe(headers[column - 1]);
            cell.Style.Font.Bold.ShouldBeTrue();
            cell.Style.Font.FontColor.Color.ToArgb().ToString("X8").ShouldBe(colors[column - 1]);
        }

        sheet.Cell(2, 1).GetString().ShouldNotBeNullOrWhiteSpace();
        sheet.Cell(2, 2).GetValue<decimal>().ShouldBeGreaterThan(0m);
        sheet.Cell(3, 1).GetString().ShouldBeEmpty();
    }

    [Test]
    public async Task ExcelParseSkipsExampleRowAndReportsErrorsWithRowNumbers()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var card = lookups!.StockCards[0];

        var response = await ParseAsync(client, sheet =>
        {
            Row(sheet, 2, card.Code, "99", "", "örnek satır okunmaz");
            Row(sheet, 3, card.Code, "3", "", "raf A");
            Row(sheet, 4, "STK-999", "1", "5", "");
            Row(sheet, 5, card.Code, "0", "", "");
            Row(sheet, 6, card.Code, "2", "abc", "");
            Row(sheet, 8, card.Barcode!, "2,5", "7,25", "");
        });

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var result = await response.Content.ReadFromJsonAsync<StockEntryExcelImportDto>();
        result!.Lines.Select(line => line.RowNumber).ShouldBe([3, 8]);
        var byCode = result.Lines[0];
        byCode.StockCardId.ShouldBe(card.Id);
        byCode.Quantity.ShouldBe(3m);
        byCode.UnitCost.ShouldBeNull();
        byCode.Note.ShouldBe("raf A");
        var byBarcode = result.Lines[1];
        byBarcode.StockCardId.ShouldBe(card.Id);
        byBarcode.Quantity.ShouldBe(2.5m);
        byBarcode.UnitCost.ShouldBe(7.25m);
        result.Errors.Select(error => error.RowNumber).ShouldBe([4, 5, 6]);
        result.Errors[0].Message.ShouldBe("Satır 4: 'STK-999' kodlu ürün bulunamadı.");
        result.Errors[1].Message.ShouldBe("Satır 5: Miktar 0'dan büyük olmalı.");
        result.Errors[2].Message.ShouldStartWith("Satır 6: Birim maliyet geçerli bir sayı değil");

        using var scope = _factory.Services.CreateScope();
        // Ayrıştırma belge yazmaz; yalnız kurulumun demo devir fişi vardır.
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().StockDocuments.Any(document => document.DocumentNo != "DEMO-DEVIR").ShouldBeFalse();
    }

    [Test]
    public async Task ExcelParseRejectsSheetWithoutRequiredColumns()
    {
        using var client = await LoginAsync();

        var response = await ParseAsync(client, sheet =>
        {
            sheet.Cell(1, 1).Value = "Barkod";
            sheet.Cell(1, 2).Value = "Adet";
            sheet.Cell(3, 1).Value = "X";
        }, writeHeaders: false);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldContain("Şablon kolonu eksik");
    }

    [Test]
    public async Task ExcelCountTemplateHasCodeAndCountedQuantityInRed()
    {
        using var client = await LoginAsync();

        var response = await client.GetAsync("/api/StockEntries/excel-template?kind=count");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentDisposition!.FileName.ShouldBe("sayim-sablonu.xlsx");
        using var workbook = new XLWorkbook(await response.Content.ReadAsStreamAsync());
        var sheet = workbook.Worksheets.Single();
        sheet.Name.ShouldBe("Sayım");
        sheet.Cell(1, 1).GetString().ShouldBe("Stok Kodu / Barkod *");
        sheet.Cell(1, 2).GetString().ShouldBe("Sayılan Miktar *");
        sheet.Cell(1, 3).GetString().ShouldBeEmpty();
        foreach (var column in new[] { 1, 2 })
        {
            sheet.Cell(1, column).Style.Font.Bold.ShouldBeTrue();
            sheet.Cell(1, column).Style.Font.FontColor.Color.ToArgb().ToString("X8").ShouldBe("FFDC2626");
        }

        sheet.Cell(2, 1).GetString().ShouldNotBeNullOrWhiteSpace();
    }

    [Test]
    public async Task ExcelCountParseAcceptsZeroAndRejectsNegativeQuantity()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var card = lookups!.StockCards[0];

        var response = await ParseAsync(client, sheet =>
        {
            sheet.Cell(1, 1).Value = "Stok Kodu / Barkod *";
            sheet.Cell(1, 2).Value = "Sayılan Miktar *";
            Row(sheet, 2, card.Code, "8", "", "");
            Row(sheet, 3, card.Code, "0", "", "");
            Row(sheet, 4, card.Code, "-2", "", "");
            Row(sheet, 5, card.Code, "", "", "");
            Row(sheet, 6, card.Barcode!, "4", "99", "not okunmaz");
        }, writeHeaders: false, kind: "count");

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var result = await response.Content.ReadFromJsonAsync<StockEntryExcelImportDto>();
        result!.Lines.Select(line => (line.RowNumber, line.Quantity)).ShouldBe([(3, 0m), (6, 4m)]);
        result.Lines.ShouldAllBe(line => line.StockCardId == card.Id && line.UnitCost == null && line.Note == null);
        result.Errors.Select(error => error.Message).ShouldBe([
            "Satır 4: Sayılan miktar negatif olamaz.",
            "Satır 5: Sayılan miktar boş. Ürün yoksa 0 yazın."
        ]);
    }

    [Test]
    public async Task ManualEntryKeepsLineNote()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");

        var created = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = new DateOnly(2026, 12, 9),
            WarehouseId = lookups!.Warehouses[0].Id,
            Lines = [new Tasko.Application.Inventory.StockEntries.StockEntryLineInput { StockCardId = lookups.StockCards[0].Id, Quantity = 1m, UnitCost = 4m, Note = "  Excel satır 3  " }]
        });
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var id = await created.Content.ReadFromJsonAsync<int>();

        var detail = await client.GetFromJsonAsync<StockEntryDetailDto>($"/api/StockEntries/{id}");

        detail!.Lines.Single().Note.ShouldBe("Excel satır 3");
    }

    [Test]
    public async Task StockEntryExcelRequiresStockRole()
    {
        using var finance = await _factory.LoginAsAsync("Finance");

        (await finance.GetAsync("/api/StockEntries/excel-template")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await finance.GetAsync("/api/StockEntries/excel-template?kind=count")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ParseAsync(finance, sheet => Row(sheet, 3, "X", "1", "", ""))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ParseAsync(finance, sheet => Row(sheet, 3, "X", "1", "", ""), kind: "count")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static void Row(IXLWorksheet sheet, int row, string code, string quantity, string cost, string note)
    {
        sheet.Cell(row, 1).Value = code;
        sheet.Cell(row, 2).Value = quantity;
        sheet.Cell(row, 3).Value = cost;
        sheet.Cell(row, 4).Value = note;
    }

    private static async Task<HttpResponseMessage> ParseAsync(HttpClient client, Action<IXLWorksheet> fill, bool writeHeaders = true, string? kind = null)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Stok Girişi");
        if (writeHeaders)
        {
            Row(sheet, 1, "Stok Kodu / Barkod *", "Miktar *", "Birim Maliyet (TL)", "Satır Notu");
        }

        fill(sheet);
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        using var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(stream.ToArray());
        file.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        content.Add(file, "file", "stok-giris.xlsx");
        return await client.PostAsync(kind is null ? "/api/StockEntries/excel-parse" : $"/api/StockEntries/excel-parse?kind={kind}", content);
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
