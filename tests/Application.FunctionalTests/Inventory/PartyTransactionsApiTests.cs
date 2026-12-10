using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Parties;
using Tasko.Application.Parties.Customers.Commands.CreateCustomer;
using Tasko.Application.Parties.Customers.Commands.RecordCustomerCollection;
using Tasko.Application.Parties.Customers.Commands.RecordCustomerOpeningBalance;
using Tasko.Application.Parties.Suppliers.Commands.CreateSupplier;
using Tasko.Application.Parties.Suppliers.Commands.RecordSupplierOpeningBalance;
using Tasko.Application.Parties.Suppliers.Commands.RecordSupplierPayment;
using Tasko.Application.Parties.Transactions;
using Tasko.Domain.Constants;
using Tasko.Domain.Enums;

namespace Tasko.ApiTests;

/// <summary>Cari Hareket Listesi: iki defter tek listede, kart özet raporuyla aynı Borç/Alacak yönü.</summary>
public class PartyTransactionsApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task BothLedgersAppearWithDebitCreditDirectionMatchingCardReports()
    {
        using var client = await _factory.LoginAsAsync(Roles.Administrator);
        var (customerId, supplierId) = await SeedAsync(client);

        var rows = (await client.GetFromJsonAsync<List<PartyTransactionDto>>("/api/PartyTransactions"))!;
        var mine = rows.Where(row => (row.Party == PartyTransactionParty.Customer && row.PartyId == customerId)
            || (row.Party == PartyTransactionParty.Supplier && row.PartyId == supplierId)).ToList();
        mine.Count.ShouldBe(4);

        var opening = mine.Single(row => row.Party == PartyTransactionParty.Customer && row.Category == "Cari Devir");
        opening.Debit.ShouldBe(10000m);
        opening.Credit.ShouldBe(0m);
        opening.PartyName.ShouldBe("Hareket A.Ş.");
        var collection = mine.Single(row => row.Category == "Tahsilat");
        collection.Credit.ShouldBe(4000m);
        collection.PaymentMethod.ShouldBe(PaymentMethod.Cash);

        var payable = mine.Single(row => row.Party == PartyTransactionParty.Supplier && row.Category == "Cari Devir");
        payable.Credit.ShouldBe(3000m);
        payable.Debit.ShouldBe(0m);
        var payment = mine.Single(row => row.Category == "Ödeme");
        payment.Debit.ShouldBe(1000m);

        var year = DateOnly.FromDateTime(DateTime.UtcNow).Year;
        foreach (var (resource, id, party) in new[] { ("Customers", customerId, PartyTransactionParty.Customer), ("Suppliers", supplierId, PartyTransactionParty.Supplier) })
        {
            var report = (await client.GetFromJsonAsync<PartySummaryReportDto>($"/api/{resource}/{id}/summary-report?year={year}"))!;
            foreach (var status in report.MovementStatuses.Where(status => status.Total > 0))
            {
                var listed = mine.Where(row => row.Party == party && row.Category == status.Category).ToList();
                listed.Sum(row => row.Debit).ShouldBe(status.Debit, status.Category);
                listed.Sum(row => row.Credit).ShouldBe(status.Credit, status.Category);
            }
        }
    }

    [Test]
    public async Task PartyFilterAndDateRangeNarrowTheList()
    {
        using var client = await _factory.LoginAsAsync(Roles.Administrator);
        await SeedAsync(client);

        var suppliersOnly = (await client.GetFromJsonAsync<List<PartyTransactionDto>>("/api/PartyTransactions?party=Supplier"))!;
        suppliersOnly.ShouldNotBeEmpty();
        suppliersOnly.ShouldAllBe(row => row.Party == PartyTransactionParty.Supplier);

        var raw = await client.GetStringAsync("/api/PartyTransactions?party=Supplier");
        raw.ShouldContain("\"party\":\"Supplier\"");

        var lastYear = DateOnly.FromDateTime(DateTime.UtcNow).Year - 1;
        var past = (await client.GetFromJsonAsync<List<PartyTransactionDto>>($"/api/PartyTransactions?dateFrom={lastYear}-01-01&dateTo={lastYear}-12-31"))!;
        past.ShouldBeEmpty();
    }

    [Test]
    public async Task RangeLongerThanOneYearOrReversedIsRejected()
    {
        using var client = await _factory.LoginAsAsync(Roles.Administrator);

        (await client.GetAsync("/api/PartyTransactions?dateFrom=2024-01-01&dateTo=2025-06-30")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.GetAsync("/api/PartyTransactions?dateFrom=2025-06-30&dateTo=2025-01-01")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task StockClerkCannotReadPartyTransactions()
    {
        using var client = await _factory.LoginAsAsync(Roles.StockClerk);
        (await client.GetAsync("/api/PartyTransactions")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static async Task<(int CustomerId, int SupplierId)> SeedAsync(HttpClient client)
    {
        var customerResponse = await client.PostAsJsonAsync("/api/Customers", new CreateCustomerCommand
        {
            PartyKind = PartyKind.Company,
            Title = "Hareket A.Ş.",
            TaxNumber = "1234567890"
        });
        customerResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        var customerId = await customerResponse.Content.ReadFromJsonAsync<int>();

        var supplierResponse = await client.PostAsJsonAsync("/api/Suppliers", new CreateSupplierCommand
        {
            PartyKind = PartyKind.Company,
            Title = "Hareket Tedarik Ltd.",
            TaxNumber = "9876543217"
        });
        supplierResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        var supplierId = await supplierResponse.Content.ReadFromJsonAsync<int>();

        (await client.PostAsJsonAsync($"/api/Customers/{customerId}/opening-balance", new RecordCustomerOpeningBalanceCommand { CustomerId = customerId, Amount = 10000m }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.PostAsJsonAsync($"/api/Customers/{customerId}/collections", new RecordCustomerCollectionCommand { CustomerId = customerId, Amount = 4000m, PaymentMethod = PaymentMethod.Cash, CashAccountId = await FinanceTestData.CashAccountIdAsync(client) }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.PostAsJsonAsync($"/api/Suppliers/{supplierId}/opening-balance", new RecordSupplierOpeningBalanceCommand { SupplierId = supplierId, Amount = 3000m }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.PostAsJsonAsync($"/api/Suppliers/{supplierId}/payments", new RecordSupplierPaymentCommand { SupplierId = supplierId, Amount = 1000m, PaymentMethod = PaymentMethod.Cash, CashAccountId = await FinanceTestData.CashAccountIdAsync(client) }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        return (customerId, supplierId);
    }
}
