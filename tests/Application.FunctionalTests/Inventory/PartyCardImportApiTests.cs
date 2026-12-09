using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Parties;
using Tasko.Application.Parties.Import;
using Tasko.Application.Parties.Suppliers.Queries.GetSupplierDetail;
using Tasko.Domain.Constants;
using Tasko.Domain.Enums;

namespace Tasko.ApiTests;

/// <summary>4.12: cari kart Excel aktarımı (Müşteri Kartı Aktarım Şablonu).</summary>
public class PartyCardImportApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task TemplateHasAllColumnsAndItsSampleRowsImport()
    {
        using var client = await _factory.LoginAsAsync(Roles.Administrator);
        var template = await client.GetAsync("/api/Customers/import-template");
        template.StatusCode.ShouldBe(HttpStatusCode.OK);
        var bytes = await template.Content.ReadAsByteArrayAsync();
        using (var workbook = new XLWorkbook(new MemoryStream(bytes)))
        {
            var headers = workbook.Worksheets.First().Row(1).CellsUsed().Select(cell => cell.GetString()).ToList();
            headers.ShouldBe(PartyCardExcelColumns.Ordered.Select(column => column.Header).ToList());
        }

        var imported = await PostAsync(client, "Customers", bytes, dryRun: false);
        imported.Imported.ShouldBeTrue(string.Join(" | ", imported.Rows.SelectMany(row => row.Errors)));
        imported.Rows.Count.ShouldBe(2);

        var list = (await client.GetFromJsonAsync<List<CustomerListItemDto>>("/api/Customers"))!;
        list.ShouldContain(row => row.Name == "Örnek Ticaret Ltd. Şti.");
        list.ShouldContain(row => row.Name == "Ayşe Yılmaz" && row.Phone == "5551112233");
    }

    [Test]
    public async Task DryRunWritesNothingAndBlankCodesComeFromTheSeries()
    {
        using var client = await _factory.LoginAsAsync(Roles.Administrator);
        var before = (await client.GetFromJsonAsync<List<CustomerListItemDto>>("/api/Customers"))!.Count;
        var file = Workbook(
            Row(name: "Birinci A.Ş.", vkn: "1234567890"),
            Row(name: "İkinci A.Ş.", vkn: "9876543217"));

        var preview = await PostAsync(client, "Customers", file, dryRun: true);
        preview.Imported.ShouldBeFalse();
        preview.ValidCount.ShouldBe(2);
        (await client.GetFromJsonAsync<List<CustomerListItemDto>>("/api/Customers"))!.Count.ShouldBe(before);

        var imported = await PostAsync(client, "Customers", file, dryRun: false);
        imported.Imported.ShouldBeTrue();
        imported.Rows.Select(row => row.Code).ShouldBe(["0000000002", "0000000003"]);
    }

    [Test]
    public async Task AnyInvalidRowRejectsTheWholeFileWithRowNumbers()
    {
        using var client = await _factory.LoginAsAsync(Roles.Administrator);
        var before = (await client.GetFromJsonAsync<List<CustomerListItemDto>>("/api/Customers"))!.Count;
        var file = Workbook(
            Row(name: "Geçerli A.Ş.", vkn: "1234567890"),
            Row(name: "Dövizli A.Ş.", vkn: "1234567890", currency: "USD"),
            Row(name: "Belirsiz A.Ş.", vkn: "1234567890", online: "Belki"),
            Row(name: "Tipsiz", vkn: "1234567890", kind: "Ortaklık"),
            Row(name: "Hatalı VKN A.Ş.", vkn: "1234567891"),
            Row(name: "Kodlu A.Ş.", vkn: "1234567890", code: "0000000001"),
            Row(name: "Sevk A.Ş.", vkn: "1234567890", addressType: "Sevk Adresi"));

        var result = await PostAsync(client, "Customers", file, dryRun: false);

        result.Imported.ShouldBeFalse();
        result.ErrorCount.ShouldBe(6);
        result.Rows.Single(row => row.RowNumber == 2).IsValid.ShouldBeTrue();
        result.Rows.Single(row => row.RowNumber == 3).Errors.ShouldContain(error => error.Contains("TRY"));
        result.Rows.Single(row => row.RowNumber == 4).Errors.ShouldContain(error => error.Contains("Evet ya da Hayır"));
        result.Rows.Single(row => row.RowNumber == 5).Errors.ShouldContain(error => error.Contains("Şirket ya da Kişi"));
        result.Rows.Single(row => row.RowNumber == 6).Errors.ShouldContain(error => error.Contains("VKN"));
        result.Rows.Single(row => row.RowNumber == 7).Errors.ShouldContain(error => error.Contains("kodu kullanılıyor"));
        result.Rows.Single(row => row.RowNumber == 8).Errors.ShouldContain(error => error.Contains("Fatura Adresi"));
        (await client.GetFromJsonAsync<List<CustomerListItemDto>>("/api/Customers"))!.Count.ShouldBe(before);
    }

    [Test]
    public async Task SupplierImportKeepsFirstWordOfTaxOfficeAndPrimaryInvoiceAddress()
    {
        using var client = await _factory.LoginAsAsync(Roles.Administrator);
        var file = Workbook(Row(name: "Kâğıt Tedarik Ltd.", vkn: "1234567890", taxOffice: "KADIKÖY VERGİ DAİRESİ", city: "İstanbul", days: "45", eInvoice: "Evet"));

        var result = await PostAsync(client, "Suppliers", file, dryRun: false);

        result.Imported.ShouldBeTrue(string.Join(" | ", result.Rows.SelectMany(row => row.Errors)));
        var list = (await client.GetFromJsonAsync<List<PartyCardDto>>("/api/Suppliers"))!;
        var id = list.Single(row => row.Name == "Kâğıt Tedarik Ltd.").Id;
        var detail = (await client.GetFromJsonAsync<SupplierDetailDto>($"/api/Suppliers/{id}"))!;
        detail.AccountCategory.ShouldBe("320.01");
        detail.TaxOffice.ShouldBe("KADIKÖY");
        detail.PaymentTermDays.ShouldBe(45);
        detail.IsEInvoiceTaxpayer.ShouldBeTrue();
        var address = detail.Addresses.ShouldHaveSingleItem();
        address.AddressType.ShouldBe(PartyAddressType.Invoice);
        address.IsPrimary.ShouldBeTrue();
        address.City.ShouldBe("İstanbul");
    }

    [Test]
    public async Task StockClerkCannotImportCards()
    {
        using var client = await _factory.LoginAsAsync(Roles.StockClerk);
        using var content = FileContent(Workbook(Row(name: "Yetkisiz A.Ş.", vkn: "1234567890")));
        var response = await client.PostAsync("/api/Customers/import?dryRun=true", content);
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static async Task<PartyCardImportDto> PostAsync(HttpClient client, string resource, byte[] file, bool dryRun)
    {
        using var content = FileContent(file);
        var response = await client.PostAsync($"/api/{resource}/import?dryRun={(dryRun ? "true" : "false")}", content);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PartyCardImportDto>())!;
    }

    private static MultipartFormDataContent FileContent(byte[] bytes)
    {
        var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        content.Add(file, "file", "cariler.xlsx");
        return content;
    }

    private static Dictionary<string, string> Row(
        string name,
        string vkn,
        string kind = "Şirket",
        string currency = "TRY",
        string online = "Hayır",
        string code = "",
        string addressType = "",
        string taxOffice = "",
        string city = "",
        string days = "",
        string eInvoice = "Hayır") => new()
    {
        [PartyCardExcelColumns.Code] = code,
        [PartyCardExcelColumns.Name] = name,
        [PartyCardExcelColumns.Title] = name,
        [PartyCardExcelColumns.Currency] = currency,
        [PartyCardExcelColumns.Kind] = kind,
        [PartyCardExcelColumns.TaxOffice] = taxOffice,
        [PartyCardExcelColumns.Vkn] = vkn,
        [PartyCardExcelColumns.OnlineReconciliation] = online,
        [PartyCardExcelColumns.UsedOnInvoice] = "Evet",
        [PartyCardExcelColumns.AddressType] = addressType,
        [PartyCardExcelColumns.City] = city,
        [PartyCardExcelColumns.PaymentTermDays] = days,
        [PartyCardExcelColumns.EInvoice] = eInvoice,
        [PartyCardExcelColumns.EDespatch] = "Hayır"
    };

    private static byte[] Workbook(params Dictionary<string, string>[] rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Cariler");
        var columns = PartyCardExcelColumns.Ordered;
        for (var i = 0; i < columns.Count; i++)
        {
            sheet.Cell(1, i + 1).Value = columns[i].Header;
        }

        for (var r = 0; r < rows.Length; r++)
        {
            for (var i = 0; i < columns.Count; i++)
            {
                if (rows[r].TryGetValue(columns[i].Key, out var value))
                {
                    sheet.Cell(r + 2, i + 1).SetValue(value);
                }
            }
        }

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }
}
