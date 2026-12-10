using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Tasko.Application.Finance.CashAccounts;
using Tasko.Application.Finance.FinanceDocuments;
using Tasko.Application.Inventory.StockEntries;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Migration;
using Tasko.Application.Parties.Customers.Commands.CreateCustomer;
using Tasko.Domain.Constants;
using Tasko.Domain.Enums;
using Tasko.Domain.Finance;
using Tasko.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

public class MigrationVerificationApiTests
{
    private static readonly DateOnly Today = new(2026, 12, 10);

    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task MigratedBalancesMatchTheControlFileWithZeroDifferenceAndMismatchesAreReported()
    {
        using var client = await _factory.LoginAsAsync(Roles.Administrator);
        var (card, warehouse, warehouseId, cardId) = await FirstCardAsync();

        var opening = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.OpeningEntry,
            DocumentDate = Today,
            WarehouseId = warehouseId,
            Lines = [new StockEntryLineInput { StockCardId = cardId, Quantity = 12m, UnitCost = 10m }]
        });
        opening.StatusCode.ShouldBe(HttpStatusCode.Created, await opening.Content.ReadAsStringAsync());
        (await client.PostAsync($"/api/StockEntries/{await opening.Content.ReadFromJsonAsync<int>()}/post", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var created = await client.PostAsJsonAsync("/api/Customers", new CreateCustomerCommand { Name = "Göç Müşterisi", TaxNumber = "1234567890" });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var customerId = await created.Content.ReadFromJsonAsync<int>();
        var cash = await client.PostAsJsonAsync("/api/CashAccounts", new SaveCashAccountCommand { Name = "Göç Kasası", AccountType = CashAccountType.Cash });
        cash.StatusCode.ShouldBe(HttpStatusCode.Created);
        var cashAccount = (await cash.Content.ReadFromJsonAsync<CashAccountDto>())!;
        await PostFinanceAsync(client, FinanceDocumentType.Opening, Line(FinanceAccountKind.Customer, customerId, FinanceSide.Debit, 150m));
        await PostFinanceAsync(client, FinanceDocumentType.Collection,
            Line(FinanceAccountKind.Cash, cashAccount.Id, FinanceSide.Debit, 100m, isHeader: true),
            Line(FinanceAccountKind.Customer, customerId, FinanceSide.Credit, 100m));
        var customerCode = await CustomerCodeAsync(customerId);

        var checks = await Checks(client);
        checks.AllPassed.ShouldBeTrue(string.Join(" | ", checks.Checks.Select(check => $"{check.Key}: {check.Detail} {string.Join(";", check.Items)}")));
        checks.Checks.Select(check => check.Key).ShouldBe(["stok-bakiye", "eksi-stok", "cari-defter", "taslak"]);

        var matched = await CompareAsync(client,
            Row("Stok", card, warehouse, "12"),
            Row("stok", card, "", "12"),
            Row("Müşteri", customerCode, "", "50"),
            Row("Kasa", cashAccount.Code, "", "100,00"));
        matched.Matches.ShouldBeTrue(string.Join(" | ", matched.Rows.Select(row => $"{row.Kind} {row.Code} {row.Status} {row.Error} {row.Actual}")));
        matched.EqualCount.ShouldBe(4);
        matched.Rows.ShouldAllBe(row => row.Difference == 0m);

        var mismatched = await CompareAsync(client,
            Row("Müşteri", customerCode, "", "60"),
            Row("Tedarikçi", "YOK-001", "", "10"),
            Row("Çek", "1", "", "1"));
        mismatched.Matches.ShouldBeFalse();
        var different = mismatched.Rows[0];
        different.Status.ShouldBe("Different");
        different.Name.ShouldBe("Göç Müşterisi");
        different.Actual.ShouldBe(50m);
        different.Difference.ShouldBe(-10m);
        mismatched.Rows[1].Error.ShouldBe("Tedarikçi bulunamadı.");
        mismatched.Rows[2].Error.ShouldNotBeNull().ShouldContain("Tür");
        (mismatched.DifferentCount, mismatched.ErrorCount).ShouldBe((1, 2));

        // Taslak fiş ve bozuk depo bakiyesi iç kontrolde yakalanır.
        (await client.PostAsJsonAsync("/api/FinanceDocuments", new SaveFinanceDocumentCommand
        {
            DocumentType = FinanceDocumentType.Opening,
            DocumentDate = Today,
            Lines = [Line(FinanceAccountKind.Customer, customerId, FinanceSide.Debit, 5m)]
        })).StatusCode.ShouldBe(HttpStatusCode.Created);
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var balance = await context.StockBalances.SingleAsync(item => item.StockCardId == cardId && item.WarehouseId == warehouseId);
            balance.Quantity = 11m;
            await context.SaveChangesAsync();
        }

        checks = await Checks(client);
        checks.AllPassed.ShouldBeFalse();
        var stock = checks.Checks.Single(check => check.Key == "stok-bakiye");
        stock.Passed.ShouldBeFalse();
        stock.Items.ShouldHaveSingleItem().ShouldContain("bakiye 11, hareket 12");
        checks.Checks.Single(check => check.Key == "taslak").Passed.ShouldBeFalse();
        checks.Checks.Single(check => check.Key == "cari-defter").Passed.ShouldBeTrue();
    }

    [Test]
    public async Task TemplateDownloadsAndOnlyAdministratorAndFinanceSeeTheReport()
    {
        using var finance = await _factory.LoginAsAsync(Roles.Finance);
        (await finance.GetAsync("/api/MigrationChecks")).StatusCode.ShouldBe(HttpStatusCode.OK);
        var template = await finance.GetAsync("/api/MigrationChecks/template");
        template.StatusCode.ShouldBe(HttpStatusCode.OK);
        using (var workbook = new XLWorkbook(await template.Content.ReadAsStreamAsync()))
        {
            var sheet = workbook.Worksheet(1);
            Enumerable.Range(1, 4).Select(column => sheet.Cell(1, column).GetString()).ShouldBe(MigrationBalanceColumns.Ordered);
        }

        foreach (var role in new[] { Roles.StockClerk, Roles.B2CManager })
        {
            using var client = await _factory.LoginAsAsync(role);
            (await client.GetAsync("/api/MigrationChecks")).StatusCode.ShouldBe(HttpStatusCode.Forbidden, role);
            (await client.PostAsync("/api/MigrationChecks/compare", FileContent(Workbook(Row("Kasa", "X", "", "1"))))).StatusCode.ShouldBe(HttpStatusCode.Forbidden, role);
        }
    }

    private async Task<(string Card, string Warehouse, int WarehouseId, int CardId)> FirstCardAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var warehouse = await context.Warehouses.OrderBy(item => item.Id).FirstAsync();
        var card = await context.StockCards.Where(item => item.CardType != StockCardType.Service && !item.IsBundle).OrderBy(item => item.Id).FirstAsync();
        return (card.Code, warehouse.Code, warehouse.Id, card.Id);
    }

    private async Task<string> CustomerCodeAsync(int customerId)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await context.Customers.Where(item => item.Id == customerId).Select(item => item.Code).SingleAsync();
    }

    private static async Task<MigrationChecksDto> Checks(HttpClient client) =>
        (await client.GetFromJsonAsync<MigrationChecksDto>("/api/MigrationChecks"))!;

    private static async Task<MigrationBalanceComparisonDto> CompareAsync(HttpClient client, params Dictionary<string, string>[] rows)
    {
        var response = await client.PostAsync("/api/MigrationChecks/compare", FileContent(Workbook(rows)));
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<MigrationBalanceComparisonDto>())!;
    }

    private static async Task PostFinanceAsync(HttpClient client, FinanceDocumentType type, params FinanceDocumentLineInput[] lines)
    {
        var saved = await client.PostAsJsonAsync("/api/FinanceDocuments", new SaveFinanceDocumentCommand { DocumentType = type, DocumentDate = Today, Lines = lines });
        saved.StatusCode.ShouldBe(HttpStatusCode.Created, await saved.Content.ReadAsStringAsync());
        var posted = await client.PostAsync($"/api/FinanceDocuments/{await saved.Content.ReadFromJsonAsync<int>()}/post", null);
        posted.StatusCode.ShouldBe(HttpStatusCode.NoContent, await posted.Content.ReadAsStringAsync());
    }

    private static FinanceDocumentLineInput Line(FinanceAccountKind kind, int id, FinanceSide side, decimal amount, bool isHeader = false) =>
        new() { AccountKind = kind, AccountId = id, Side = side, Amount = amount, IsHeader = isHeader };

    private static Dictionary<string, string> Row(string kind, string code, string warehouse, string expected) => new()
    {
        [MigrationBalanceColumns.Kind] = kind,
        [MigrationBalanceColumns.Code] = code,
        [MigrationBalanceColumns.Warehouse] = warehouse,
        [MigrationBalanceColumns.Expected] = expected
    };

    private static MultipartFormDataContent FileContent(byte[] bytes)
    {
        var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        content.Add(file, "file", "bakiye.xlsx");
        return content;
    }

    private static byte[] Workbook(params Dictionary<string, string>[] rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Bakiye Kontrol");
        var headers = MigrationBalanceColumns.Ordered;
        for (var column = 0; column < headers.Count; column++)
        {
            sheet.Cell(1, column + 1).Value = headers[column];
            for (var row = 0; row < rows.Length; row++)
            {
                sheet.Cell(row + 2, column + 1).Value = rows[row][headers[column]];
            }
        }

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }
}
