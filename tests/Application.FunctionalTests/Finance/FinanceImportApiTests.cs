using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Finance.BankAccounts;
using Tasko.Application.Finance.Banks;
using Tasko.Application.Finance.CashAccounts;
using Tasko.Application.Finance.ExpenseCards;
using Tasko.Application.Finance.FinanceDocuments;
using Tasko.Application.Finance.Import;
using Tasko.Application.Parties;
using Tasko.Application.Parties.Customers.Commands.CreateCustomer;
using Tasko.Application.Parties.Suppliers.Commands.CreateSupplier;
using Tasko.Domain.Constants;
using Tasko.Domain.Enums;
using Doc = Tasko.Application.Common.Interfaces.FinanceDocumentExcelColumns;
using Card = Tasko.Application.Common.Interfaces.ExpenseCardExcelColumns;

namespace Tasko.ApiTests;

/// <summary>Masraf kartı ve finans fişi Excel aktarımı: önizleme, ya hep ya hiç, taslak fiş.</summary>
public class FinanceImportApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task ExpenseCardTemplateImportsWithSeriesCodesAndDuplicateCodeRejectsFile()
    {
        using var client = await _factory.LoginAsAsync(Roles.Finance);
        var template = await client.GetAsync("/api/ExpenseCards/import-template");
        template.StatusCode.ShouldBe(HttpStatusCode.OK);
        var bytes = await template.Content.ReadAsByteArrayAsync();

        var preview = await ImportAsync(client, "ExpenseCards", bytes, dryRun: true);
        preview.Imported.ShouldBeFalse();
        preview.ValidCount.ShouldBe(2);
        (await ListCardsAsync(client)).ShouldBeEmpty();

        var result = await ImportAsync(client, "ExpenseCards", bytes, dryRun: false);
        result.Imported.ShouldBeTrue();
        result.Created.ShouldBe(["770-0001", "770-0002"]);
        var cards = await ListCardsAsync(client);
        cards.Select(card => card.Name).ShouldBe(["Elektrik Gideri", "Kargo Gideri"]);
        cards[0].PurchaseVatRate.ShouldBe(20m);

        var duplicate = await ImportAsync(client, "ExpenseCards", Workbook(Card.Ordered,
            new() { [Card.Name] = "Kira", [Card.VatRate] = "20" },
            new() { [Card.Code] = "770-0001", [Card.Name] = "Su" },
            new() { [Card.Name] = "Yemek", [Card.VatRate] = "18", [Card.Active] = "Belki" }), dryRun: false);
        duplicate.Imported.ShouldBeFalse();
        duplicate.ErrorCount.ShouldBe(2);
        duplicate.Rows[1].Errors.ShouldContain("770-0001 kodu kullanılıyor.");
        duplicate.Rows[2].Errors.ShouldContain("Alış KDV oranı 0, 1, 10 veya 20 olmalı.");
        duplicate.Rows[2].Errors.ShouldContain("Aktif kolonu Evet veya Hayır olmalı.");
        (await ListCardsAsync(client)).Count.ShouldBe(2);
    }

    [Test]
    public async Task FinanceDocumentsImportAsDraftsGroupedByGroupColumn()
    {
        using var client = await _factory.LoginAsAsync(Roles.Finance);
        var cards = await CreateCardsAsync(client);

        var bytes = Workbook(Doc.Ordered,
            Line("T1", "Tahsilat Makbuzu", "Kasa", cards.Cash, "Müşteri", cards.Customer, amount: "1.500,50", description: "Peşin"),
            Line("T1", "", "", "", "Müşteri", cards.Customer, amount: "250"),
            Line("M1", "Masraf Fişi", "Banka", cards.Bank, "", cards.Expense, amount: "1200", note: "Kasım elektrik"),
            Line("V1", "Virman", "", "", "Kasa", cards.Cash, credit: "300"),
            Line("V1", "Virman", "", "", "Banka", cards.Bank, debit: "300"));

        var result = await ImportAsync(client, "FinanceDocuments", bytes, dryRun: false);

        result.Imported.ShouldBeTrue(string.Join(" | ", result.Rows.SelectMany(row => row.Errors)));
        result.Created.ShouldBe(["TH-000001", "MF-000001", "VR-000001"]);
        var documents = await client.GetFromJsonAsync<List<FinanceDocumentListItemDto>>("/api/FinanceDocuments");
        documents!.Count.ShouldBe(3);
        documents.ShouldAllBe(document => document.Status == DocumentStatus.Draft);

        var collection = documents.Single(document => document.DocumentNo == "TH-000001");
        collection.TotalDebit.ShouldBe(1750.50m);
        collection.TotalCredit.ShouldBe(1750.50m);
        collection.Description.ShouldBe("Peşin");

        var expense = await client.GetFromJsonAsync<FinanceDocumentDetailDto>($"/api/FinanceDocuments/{documents.Single(d => d.DocumentNo == "MF-000001").Id}");
        var expenseLine = expense!.Lines.Single(line => !line.IsHeader);
        expenseLine.VatRate.ShouldBe(10m);
        expenseLine.VatAmount.ShouldBe(109.09m);
        expense.Lines.Single(line => line.IsHeader).Credit.ShouldBe(1200m);

        var cash = await client.GetFromJsonAsync<List<CashAccountDto>>("/api/CashAccounts");
        cash!.ShouldAllBe(item => item.Balance == 0m);
    }

    [Test]
    public async Task OneBadRowRejectsTheWholeFinanceFile()
    {
        using var client = await _factory.LoginAsAsync(Roles.Finance);
        var cards = await CreateCardsAsync(client);

        var result = await ImportAsync(client, "FinanceDocuments", Workbook(Doc.Ordered,
            Line("T1", "Tahsilat Makbuzu", "Kasa", cards.Cash, "Müşteri", cards.Customer, amount: "100"),
            Line("T2", "Tahsilat Makbuzu", "Kasa", cards.Cash, "Müşteri", "YOK-1", amount: "100"),
            Line("V1", "Virman", "", "", "Kasa", cards.Cash, credit: "300"),
            Line("V1", "Virman", "", "", "Banka", cards.Bank, debit: "250"),
            Line("X1", "Çek Girişi", "Kasa", cards.Cash, "Müşteri", cards.Customer, amount: "10")), dryRun: false);

        result.Imported.ShouldBeFalse();
        result.ErrorCount.ShouldBe(3);
        result.Rows.Single(row => row.RowNumber == 3).Errors.ShouldContain("Müşteri kartı bulunamadı: YOK-1.");
        result.Rows.Single(row => row.RowNumber == 4).Errors.ShouldContain(error => error.StartsWith("Fiş dengeli değil"));
        result.Rows.Single(row => row.RowNumber == 6).Errors.ShouldContain(error => error.StartsWith("Fiş tipi tanınmadı"));
        (await client.GetFromJsonAsync<List<FinanceDocumentListItemDto>>("/api/FinanceDocuments"))!.ShouldBeEmpty();
    }

    [Test]
    public async Task ImportsRequireFinanceRole()
    {
        using var client = await _factory.LoginAsAsync(Roles.StockClerk);
        (await client.GetAsync("/api/ExpenseCards/import-template")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await client.GetAsync("/api/FinanceDocuments/import-template")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var bytes = Workbook(Card.Ordered, new Dictionary<string, string> { [Card.Name] = "Kira" });
        (await client.PostAsync("/api/ExpenseCards/import?dryRun=true", FileContent(bytes))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await client.PostAsync("/api/FinanceDocuments/import?dryRun=true", FileContent(bytes))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private sealed record Codes(string Cash, string Bank, string Customer, string Supplier, string Expense);

    private static async Task<Codes> CreateCardsAsync(HttpClient client)
    {
        var cash = await client.PostAsJsonAsync("/api/CashAccounts", new SaveCashAccountCommand { Name = "Merkez Kasa", AccountType = CashAccountType.Cash });
        cash.StatusCode.ShouldBe(HttpStatusCode.Created, await cash.Content.ReadAsStringAsync());
        var bank = await client.PostAsJsonAsync("/api/Banks", new SaveBankCommand { Name = "Garanti", SwiftCode = "TGBATRIS" });
        bank.StatusCode.ShouldBe(HttpStatusCode.Created);
        var account = await client.PostAsJsonAsync("/api/BankAccounts", new SaveBankAccountCommand
        {
            Name = "Garanti Vadesiz",
            BankId = (await bank.Content.ReadFromJsonAsync<BankDto>())!.Id,
            Iban = "TR330006100519786457841326",
            AccountType = BankAccountType.Checking
        });
        account.StatusCode.ShouldBe(HttpStatusCode.Created, await account.Content.ReadAsStringAsync());
        var customer = await client.PostAsJsonAsync("/api/Customers", new CreateCustomerCommand
        {
            Name = "Ayşe Yılmaz",
            TaxNumber = "1234567890",
            Contacts = [new PartyContactDto { ContactType = PartyContactType.Mobile, Value = "5551112233" }]
        });
        customer.StatusCode.ShouldBe(HttpStatusCode.Created, await customer.Content.ReadAsStringAsync());
        var supplier = await client.PostAsJsonAsync("/api/Suppliers", new CreateSupplierCommand { Name = "Cam Tedarik", TaxNumber = "1234567890" });
        supplier.StatusCode.ShouldBe(HttpStatusCode.Created, await supplier.Content.ReadAsStringAsync());
        var expense = await client.PostAsJsonAsync("/api/ExpenseCards", new SaveExpenseCardCommand { Name = "Elektrik", PurchaseVatRate = 10m });
        expense.StatusCode.ShouldBe(HttpStatusCode.Created, await expense.Content.ReadAsStringAsync());

        var customers = await client.GetFromJsonAsync<List<CustomerListItemDto>>("/api/Customers");
        var suppliers = await client.GetFromJsonAsync<List<SupplierListItemDto>>("/api/Suppliers");
        return new Codes(
            (await cash.Content.ReadFromJsonAsync<CashAccountDto>())!.Code,
            (await account.Content.ReadFromJsonAsync<BankAccountDto>())!.Code,
            customers!.Single(item => item.Name == "Ayşe Yılmaz").Code,
            suppliers!.Single(item => item.Name == "Cam Tedarik").Code,
            (await expense.Content.ReadFromJsonAsync<ExpenseCardDto>())!.Code);
    }

    private static Dictionary<string, string> Line(
        string group, string type, string headerKind, string headerCode, string lineKind, string lineCode,
        string amount = "", string debit = "", string credit = "", string note = "", string description = "") => new()
    {
        [Doc.Group] = group, [Doc.Type] = type, [Doc.Date] = "10.12.2026", [Doc.Description] = description,
        [Doc.HeaderKind] = headerKind, [Doc.HeaderCode] = headerCode, [Doc.LineKind] = lineKind, [Doc.LineCode] = lineCode,
        [Doc.Amount] = amount, [Doc.Debit] = debit, [Doc.Credit] = credit, [Doc.Note] = note
    };

    private static async Task<List<ExpenseCardDto>> ListCardsAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<List<ExpenseCardDto>>("/api/ExpenseCards"))!;

    private static async Task<FinanceImportDto> ImportAsync(HttpClient client, string resource, byte[] bytes, bool dryRun)
    {
        var response = await client.PostAsync($"/api/{resource}/import?dryRun={(dryRun ? "true" : "false")}", FileContent(bytes));
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<FinanceImportDto>())!;
    }

    private static MultipartFormDataContent FileContent(byte[] bytes)
    {
        var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        content.Add(file, "file", "finans.xlsx");
        return content;
    }

    private static byte[] Workbook(IReadOnlyList<string> headers, params Dictionary<string, string>[] rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Aktarım");
        for (var i = 0; i < headers.Count; i++)
        {
            sheet.Cell(1, i + 1).Value = headers[i];
        }

        for (var r = 0; r < rows.Length; r++)
        {
            for (var i = 0; i < headers.Count; i++)
            {
                if (rows[r].TryGetValue(headers[i], out var value))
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
