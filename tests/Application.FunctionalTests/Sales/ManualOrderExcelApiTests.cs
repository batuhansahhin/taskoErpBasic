using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Sales.ChannelPrices.Commands.SaveChannelPrices;
using Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;
using Tasko.Application.Sales.Orders.Commands.ImportOrdersExcel;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

public class ManualOrderExcelApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task ManualOrderStaysDraftAndExcelImportsOnlyValidRows()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var card = lookups.StockCards[0];
        await Receive(client, warehouseId, card.Id, 5m, 10m);
        (await client.PutAsJsonAsync($"/api/products/{card.Id}/channel-prices", new SaveChannelPricesCommand
        {
            Channels =
            [
                new ChannelPriceInput { Channel = SalesChannel.Store, SalePrice = 80m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Trendyol, SalePrice = 120m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Hepsiburada, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Ciceksepeti, VatRate = 20m }
            ]
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var created = await client.PostAsJsonAsync("/api/orders", new
        {
            channel = "Trendyol",
            customerName = "Manuel Müşteri",
            city = "Kocaeli",
            district = "İzmit",
            cargoTrackingCode = "KRG1",
            lines = new[] { new { barcode = card.Barcode, quantity = 2m } }
        });
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var order = await created.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>();
        order!.OrderNumber.ShouldBe("MAN-000001");
        order.DocumentNo.ShouldStartWith("PZ-");
        order.Status.ShouldBe(MarketplaceOrderStatus.New);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.StockBalances.Single(item => item.StockCardId == card.Id && item.WarehouseId == warehouseId).Quantity.ShouldBe(5m);
            db.StockDocuments.Single(item => item.DocumentType == StockDocumentType.MarketplaceSale).Status.ShouldBe(DocumentStatus.Draft);
        }

        var template = await client.GetAsync("/api/orders/excel-template");
        template.StatusCode.ShouldBe(HttpStatusCode.OK);
        using (var workbook = new XLWorkbook(await template.Content.ReadAsStreamAsync()))
        {
            workbook.Worksheets.Count.ShouldBe(2);
            workbook.Worksheet("Siparisler").Cell(1, 1).GetString().ShouldBe("SiparisNo");
            workbook.Worksheet("Siparisler").Cell(2, 3).GetString().ShouldBe("Ayşe Yılmaz");
            workbook.Worksheet("Siparisler").Cell(3, 2).GetString().ShouldBe("Trendyol");
            workbook.Worksheet("Kullanim_Rehberi").Cell(9, 3).GetString().ShouldBe("KalanNetStok");
            workbook.Worksheet("Kullanim_Rehberi").Column(1).CellsUsed().Any(cell => cell.GetString() == card.Barcode).ShouldBeTrue();
        }

        using var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(BuildWorkbook(card.Barcode!));
        file.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        content.Add(file, "file", "siparisler.xlsx");
        var preview = await client.PostAsync("/api/orders/import-excel?dryRun=true", content);
        preview.StatusCode.ShouldBe(HttpStatusCode.OK, await preview.Content.ReadAsStringAsync());
        var previewRows = (await preview.Content.ReadFromJsonAsync<List<OrderImportRowDto>>())!;
        previewRows.Single(row => row.OrderNumber == "MAN-HATALI").IsValid.ShouldBeFalse();
        previewRows.Single(row => row.OrderNumber == "MAN-STOK").Error.ShouldBe("Satılabilir stok yetersiz.");
        previewRows.Single(row => row.OrderNumber == "MAN-GECERLI").IsValid.ShouldBeTrue();

        using var importContent = new MultipartFormDataContent();
        var importFile = new ByteArrayContent(BuildWorkbook(card.Barcode!));
        importFile.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        importContent.Add(importFile, "file", "siparisler.xlsx");
        var imported = await client.PostAsync("/api/orders/import-excel?dryRun=false", importContent);
        imported.StatusCode.ShouldBe(HttpStatusCode.OK, await imported.Content.ReadAsStringAsync());
        var importedRows = (await imported.Content.ReadFromJsonAsync<List<OrderImportRowDto>>())!;
        importedRows.Single(row => row.OrderNumber == "MAN-GECERLI").DocumentNo.ShouldStartWith("PZ-");
        importedRows.Single(row => row.OrderNumber == "MAN-HATALI").IsValid.ShouldBeFalse();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.StockBalances.Single(item => item.StockCardId == card.Id && item.WarehouseId == warehouseId).Quantity.ShouldBe(5m);
            db.MarketplaceOrders.Count().ShouldBe(2);
            db.MarketplaceOrders.Single(item => item.OrderNumber == "MAN-GECERLI").Status.ShouldBe(MarketplaceOrderStatus.New);
            db.StockDocuments.Count(item => item.DocumentType == StockDocumentType.MarketplaceSale && item.Status == DocumentStatus.Draft).ShouldBe(2);
        }
    }

    private static byte[] BuildWorkbook(string barcode)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Siparisler");
        var headers = new[] { "SiparisNo", "Kanal", "MusteriAdi", "Telefon", "Il", "Ilce", "Adres", "KargoKodu", "Barkod", "Adet", "BirimFiyat" };
        for (var index = 0; index < headers.Length; index++)
        {
            sheet.Cell(1, index + 1).Value = headers[index];
        }

        Write(sheet, 2, "MAN-HATALI", "YOK-BARKOD", 1);
        Write(sheet, 3, "MAN-STOK", barcode, 9);
        Write(sheet, 4, "MAN-GECERLI", barcode, 1);
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void Write(IXLWorksheet sheet, int row, string orderNumber, string barcode, decimal quantity)
    {
        sheet.Cell(row, 1).Value = orderNumber;
        sheet.Cell(row, 2).Value = "Trendyol";
        sheet.Cell(row, 3).Value = "Excel Müşteri";
        sheet.Cell(row, 5).Value = "Kocaeli";
        sheet.Cell(row, 9).Value = barcode;
        sheet.Cell(row, 10).Value = quantity;
    }

    private static async Task Receive(HttpClient client, int warehouseId, int stockCardId, decimal quantity, decimal unitCost)
    {
        var received = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = DateOnly.FromDateTime(DateTime.UtcNow),
            WarehouseId = warehouseId,
            Lines = [new Tasko.Application.Inventory.StockEntries.StockEntryLineInput { StockCardId = stockCardId, Quantity = quantity, UnitCost = unitCost }]
        });
        received.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = await received.Content.ReadFromJsonAsync<int>();
        (await client.PostAsync($"/api/StockEntries/{id}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private async Task<HttpClient> LoginAsync()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, AllowAutoRedirect = false });
        var response = await client.PostAsJsonAsync("/api/Users/login?useCookies=true", new { email = "administrator@localhost", password = "Administrator1!" });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return client;
    }
}
