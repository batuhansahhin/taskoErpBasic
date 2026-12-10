using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Tasko.Application.Finance.BankAccounts;
using Tasko.Application.Finance.Banks;
using Tasko.Application.Finance.CashAccounts;
using Tasko.Application.Finance.FinanceDocuments;
using Tasko.Application.Parties;
using Tasko.Application.Parties.Customers.Commands.CreateCustomer;
using Tasko.Application.Parties.Suppliers.Commands.CreateSupplier;
using Tasko.Domain.Enums;
using Tasko.Domain.Finance;
using Tasko.Infrastructure.Data;

namespace Tasko.ApiTests;

public class FinanceDocumentApiTests
{
    private static readonly DateOnly Today = new(2026, 12, 10);

    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task CollectionCreditsCustomerAndBuildsCashBalanceAndLock()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var cash = await CreateCashAsync(client);
        var customerId = await CreateCustomerAsync(client);

        var opening = await SaveAsync(client, FinanceDocumentType.Opening, Line(FinanceAccountKind.Customer, customerId, FinanceSide.Debit, 150m));
        await PostAsync(client, opening);
        var collection = await SaveAsync(client, FinanceDocumentType.Collection,
            Line(FinanceAccountKind.Cash, cash.Id, FinanceSide.Debit, 100m, isHeader: true),
            Line(FinanceAccountKind.Customer, customerId, FinanceSide.Credit, 100m));

        (await client.GetFromJsonAsync<List<CashAccountDto>>("/api/CashAccounts"))!.Single().Balance.ShouldBe(0m, "taslak bakiyeye yazmaz");
        await PostAsync(client, collection);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var entries = db.CustomerLedgerEntries.Where(e => e.CustomerId == customerId).OrderBy(e => e.Id).ToList();
            entries.Select(e => e.EntryType).ShouldBe([CustomerLedgerEntryType.OpeningBalance, CustomerLedgerEntryType.Collection]);
            entries.Select(e => e.Amount).ShouldBe([150m, -100m]);
            entries.Select(e => e.FinanceDocumentId).ShouldBe([opening, collection]);
            entries[1].PaymentMethod.ShouldBe(PaymentMethod.Cash);
        }

        var listed = (await client.GetFromJsonAsync<List<CashAccountDto>>("/api/CashAccounts"))!.Single();
        listed.Balance.ShouldBe(100m);
        listed.IsLocked.ShouldBeTrue();
        (await client.DeleteAsync($"/api/CashAccounts/{cash.Id}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var documents = await client.GetFromJsonAsync<List<FinanceDocumentListItemDto>>("/api/FinanceDocuments?documentType=Collection");
        var item = documents!.Single();
        item.DocumentNo.ShouldStartWith("TH");
        item.HeaderAccountName.ShouldBe("Merkez Kasa");
        item.TotalDebit.ShouldBe(100m);
        item.TotalCredit.ShouldBe(100m);
        item.Status.ShouldBe(DocumentStatus.Posted);
    }

    [Test]
    public async Task UnbalancedDraftIsRejectedAndPostedDocumentIsFrozen()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var cash = await CreateCashAsync(client);
        var customerId = await CreateCustomerAsync(client);

        var unbalanced = await client.PostAsJsonAsync("/api/FinanceDocuments", Command(FinanceDocumentType.Collection,
            Line(FinanceAccountKind.Cash, cash.Id, FinanceSide.Debit, 100m, isHeader: true),
            Line(FinanceAccountKind.Customer, customerId, FinanceSide.Credit, 90m)));
        unbalanced.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await unbalanced.Content.ReadAsStringAsync()).ShouldContain("dengeli değil");

        var id = await SaveAsync(client, FinanceDocumentType.Collection,
            Line(FinanceAccountKind.Cash, cash.Id, FinanceSide.Debit, 90m, isHeader: true),
            Line(FinanceAccountKind.Customer, customerId, FinanceSide.Credit, 90m));
        var edited = await client.PutAsJsonAsync($"/api/FinanceDocuments/{id}", Command(FinanceDocumentType.Collection,
            Line(FinanceAccountKind.Cash, cash.Id, FinanceSide.Debit, 60m, isHeader: true),
            Line(FinanceAccountKind.Customer, customerId, FinanceSide.Credit, 60m)));
        edited.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetFromJsonAsync<FinanceDocumentDetailDto>($"/api/FinanceDocuments/{id}"))!.Lines.Sum(l => l.Debit).ShouldBe(60m);

        await PostAsync(client, id);
        (await client.PostAsync($"/api/FinanceDocuments/{id}/post", null)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.PutAsJsonAsync($"/api/FinanceDocuments/{id}", Command(FinanceDocumentType.Collection,
            Line(FinanceAccountKind.Cash, cash.Id, FinanceSide.Debit, 1m, isHeader: true),
            Line(FinanceAccountKind.Customer, customerId, FinanceSide.Credit, 1m)))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.DeleteAsync($"/api/FinanceDocuments/{id}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var draft = await SaveAsync(client, FinanceDocumentType.Collection,
            Line(FinanceAccountKind.Cash, cash.Id, FinanceSide.Debit, 5m, isHeader: true),
            Line(FinanceAccountKind.Customer, customerId, FinanceSide.Credit, 5m));
        (await client.DeleteAsync($"/api/FinanceDocuments/{draft}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task OutgoingTransferPaysSupplierAndLocksBankAccount()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var bank = await CreateBankAccountAsync(client);
        var supplierId = await CreateSupplierAsync(client);

        await PostAsync(client, await SaveAsync(client, FinanceDocumentType.Opening,
            Line(FinanceAccountKind.Supplier, supplierId, FinanceSide.Credit, 200m),
            Line(FinanceAccountKind.Bank, bank.Id, FinanceSide.Debit, 500m)));
        await PostAsync(client, await SaveAsync(client, FinanceDocumentType.OutgoingTransfer,
            Line(FinanceAccountKind.Bank, bank.Id, FinanceSide.Credit, 80m, isHeader: true),
            Line(FinanceAccountKind.Supplier, supplierId, FinanceSide.Debit, 80m)));

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var entries = db.SupplierLedgerEntries.Where(e => e.SupplierId == supplierId).OrderBy(e => e.Id).ToList();
            entries.Select(e => e.EntryType).ShouldBe([SupplierLedgerEntryType.OpeningBalance, SupplierLedgerEntryType.Payment]);
            entries.Sum(e => e.Amount).ShouldBe(120m);
            entries[1].PaymentMethod.ShouldBe(PaymentMethod.Transfer);
        }

        var account = (await client.GetFromJsonAsync<List<BankAccountDto>>("/api/BankAccounts"))!.Single();
        account.Balance.ShouldBe(420m);
        account.IsLocked.ShouldBeTrue();
        (await client.DeleteAsync($"/api/BankAccounts/{bank.Id}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task VirementMovesCashToBank()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var cash = await CreateCashAsync(client);
        var bank = await CreateBankAccountAsync(client);

        await PostAsync(client, await SaveAsync(client, FinanceDocumentType.Virement,
            Line(FinanceAccountKind.Cash, cash.Id, FinanceSide.Credit, 30m),
            Line(FinanceAccountKind.Bank, bank.Id, FinanceSide.Debit, 30m)));

        (await client.GetFromJsonAsync<List<CashAccountDto>>("/api/CashAccounts"))!.Single().Balance.ShouldBe(-30m);
        (await client.GetFromJsonAsync<List<BankAccountDto>>("/api/BankAccounts"))!.Single().Balance.ShouldBe(30m);
        var list = await client.GetFromJsonAsync<List<FinanceDocumentListItemDto>>("/api/FinanceDocuments");
        list!.Single().DocumentNo.ShouldStartWith("VR");
    }

    [Test]
    public async Task UnknownOrForeignAccountIsRejected()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var customerId = await CreateCustomerAsync(client);

        var response = await client.PostAsJsonAsync("/api/FinanceDocuments", Command(FinanceDocumentType.Collection,
            Line(FinanceAccountKind.Cash, 999, FinanceSide.Debit, 10m, isHeader: true),
            Line(FinanceAccountKind.Customer, customerId, FinanceSide.Credit, 10m)));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldContain("Kasa bulunamadı");
    }

    [Test]
    public async Task FinanceDocumentsRequireFinanceRole()
    {
        using var clerk = await _factory.LoginAsAsync("StockClerk");

        (await clerk.GetAsync("/api/FinanceDocuments")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await clerk.GetAsync("/api/FinanceDocuments/1")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await clerk.PostAsJsonAsync("/api/FinanceDocuments", Command(FinanceDocumentType.Virement))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await clerk.PutAsJsonAsync("/api/FinanceDocuments/1", Command(FinanceDocumentType.Virement))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await clerk.PostAsync("/api/FinanceDocuments/1/post", null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await clerk.DeleteAsync("/api/FinanceDocuments/1")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static FinanceDocumentLineInput Line(FinanceAccountKind kind, int id, FinanceSide side, decimal amount, bool isHeader = false) =>
        new() { AccountKind = kind, AccountId = id, Side = side, Amount = amount, IsHeader = isHeader };

    private static SaveFinanceDocumentCommand Command(FinanceDocumentType type, params FinanceDocumentLineInput[] lines) =>
        new() { DocumentType = type, DocumentDate = Today, Lines = lines };

    private static async Task<int> SaveAsync(HttpClient client, FinanceDocumentType type, params FinanceDocumentLineInput[] lines)
    {
        var response = await client.PostAsJsonAsync("/api/FinanceDocuments", Command(type, lines));
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<int>();
    }

    private static async Task PostAsync(HttpClient client, int id)
    {
        var response = await client.PostAsync($"/api/FinanceDocuments/{id}/post", null);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    private static async Task<CashAccountDto> CreateCashAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/CashAccounts", new SaveCashAccountCommand { Name = "Merkez Kasa", AccountType = CashAccountType.Cash });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<CashAccountDto>())!;
    }

    private static async Task<BankAccountDto> CreateBankAccountAsync(HttpClient client)
    {
        var bank = await client.PostAsJsonAsync("/api/Banks", new SaveBankCommand { Name = "Garanti", SwiftCode = "TGBATRIS" });
        bank.StatusCode.ShouldBe(HttpStatusCode.Created);
        var bankId = (await bank.Content.ReadFromJsonAsync<BankDto>())!.Id;
        var response = await client.PostAsJsonAsync("/api/BankAccounts", new SaveBankAccountCommand
        {
            Name = "Garanti Vadesiz",
            BankId = bankId,
            Iban = "TR330006100519786457841326",
            AccountType = BankAccountType.Checking
        });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<BankAccountDto>())!;
    }

    private static async Task<int> CreateCustomerAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/Customers", new CreateCustomerCommand
        {
            Name = "Ayşe Yılmaz",
            TaxNumber = "1234567890",
            Contacts = [new PartyContactDto { ContactType = PartyContactType.Mobile, Value = "5551112233" }]
        });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<int>();
    }

    private static async Task<int> CreateSupplierAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/Suppliers", new CreateSupplierCommand { Name = "Cam Tedarik", TaxNumber = "1234567890" });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<int>();
    }
}
