using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Tasko.Application.Finance.BankAccounts;
using Tasko.Application.Finance.Banks;
using Tasko.Application.Finance.CashAccounts;
using Tasko.Application.Finance.ExpenseCards;
using Tasko.Application.Finance.FinanceDocuments;
using Tasko.Application.Parties;
using Tasko.Application.Parties.Customers.Commands.CreateCustomer;
using Tasko.Application.Parties.Customers.Commands.RecordCustomerCollection;
using Tasko.Application.Parties.Customers.Commands.RecordCustomerOpeningBalance;
using Tasko.Application.Parties.Suppliers.Commands.CreateSupplier;
using Tasko.Application.Parties.Suppliers.Commands.RecordSupplierOpeningBalance;
using Tasko.Application.Parties.Suppliers.Commands.RecordSupplierPayment;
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
    public async Task PassiveCustomerDebtCanStillBeCollectedButPassiveCashCannotBeUsed()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var cash = await CreateCashAsync(client);
        var customerId = await CreateCustomerAsync(client);
        await PostAsync(client, await SaveAsync(client, FinanceDocumentType.Opening, Line(FinanceAccountKind.Customer, customerId, FinanceSide.Debit, 125m)));
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Customers.Single(card => card.Id == customerId).IsActive = false;
            await db.SaveChangesAsync();
        }

        var collection = await client.PostAsJsonAsync($"/api/Customers/{customerId}/collections", new RecordCustomerCollectionCommand
        {
            CustomerId = customerId, Amount = 50m, PaymentMethod = PaymentMethod.Cash, CashAccountId = cash.Id
        });
        collection.StatusCode.ShouldBe(HttpStatusCode.OK, await collection.Content.ReadAsStringAsync());
        (await collection.Content.ReadFromJsonAsync<CustomerBalanceDto>())!.Balance.ShouldBe(75m);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.CashAccounts.Single(card => card.Id == cash.Id).IsActive = false;
            await db.SaveChangesAsync();
        }

        var passiveCash = await client.PostAsJsonAsync("/api/FinanceDocuments", Command(FinanceDocumentType.Collection,
            Line(FinanceAccountKind.Cash, cash.Id, FinanceSide.Debit, 10m, isHeader: true),
            Line(FinanceAccountKind.Customer, customerId, FinanceSide.Credit, 10m)));
        passiveCash.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await passiveCash.Content.ReadAsStringAsync()).ShouldContain("Kasa bulunamadı veya pasif");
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
    public async Task ExpenseCardTakes770CodeAndLocksAfterExpenseDocument()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var form = await client.GetFromJsonAsync<ExpenseCardFormDto>("/api/ExpenseCards/form");
        form!.NextCode.ShouldStartWith("770");
        form.VatRates.ShouldBe([0m, 1m, 10m, 20m]);

        (await client.PostAsJsonAsync("/api/ExpenseCards", new SaveExpenseCardCommand { Name = "Kira", PurchaseVatRate = 18m }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var card = await CreateExpenseCardAsync(client, "Elektrik", 20m);
        card.Code.ShouldBe(form.NextCode);
        card.AccountCategory.ShouldBe("770");
        var cash = await CreateCashAsync(client);

        var id = await SaveAsync(client, FinanceDocumentType.Expense,
            Line(FinanceAccountKind.Cash, cash.Id, FinanceSide.Credit, 240m, isHeader: true),
            Line(FinanceAccountKind.Expense, card.Id, FinanceSide.Debit, 240m));
        var detail = await client.GetFromJsonAsync<FinanceDocumentDetailDto>($"/api/FinanceDocuments/{id}");
        detail!.DocumentNo.ShouldStartWith("MF");
        var expenseLine = detail.Lines.Single(l => l.AccountKind == FinanceAccountKind.Expense);
        expenseLine.VatRate.ShouldBe(20m, "boş KDV kartın alış KDV'sinden gelir");
        expenseLine.VatAmount.ShouldBe(40m);
        expenseLine.AccountName.ShouldBe("Elektrik");
        await PostAsync(client, id);

        (await client.GetFromJsonAsync<List<CashAccountDto>>("/api/CashAccounts"))!.Single().Balance.ShouldBe(-240m);
        (await client.GetFromJsonAsync<List<ExpenseCardDto>>("/api/ExpenseCards"))!.Single().IsLocked.ShouldBeTrue();
        (await client.DeleteAsync($"/api/ExpenseCards/{card.Id}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var unused = await CreateExpenseCardAsync(client, "Kırtasiye", 10m);
        (await client.DeleteAsync($"/api/ExpenseCards/{unused.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task ExpenseCardIsRejectedOutsideExpenseDocument()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var cash = await CreateCashAsync(client);
        var card = await CreateExpenseCardAsync(client, "Kira", 20m);

        var response = await client.PostAsJsonAsync("/api/FinanceDocuments", Command(FinanceDocumentType.Payment,
            Line(FinanceAccountKind.Cash, cash.Id, FinanceSide.Credit, 100m, isHeader: true),
            Line(FinanceAccountKind.Expense, card.Id, FinanceSide.Debit, 100m)));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task CardCollectionAndPaymentGoThroughFinanceDocuments()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var cash = await CreateCashAsync(client);
        var bank = await CreateBankAccountAsync(client);
        var customerId = await CreateCustomerAsync(client);
        var supplierId = await CreateSupplierAsync(client);

        (await client.PostAsJsonAsync($"/api/Customers/{customerId}/opening-balance", new RecordCustomerOpeningBalanceCommand { CustomerId = customerId, Amount = 500m }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.PostAsJsonAsync($"/api/Suppliers/{supplierId}/opening-balance", new RecordSupplierOpeningBalanceCommand { SupplierId = supplierId, Amount = 300m }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        var noAccount = await client.PostAsJsonAsync($"/api/Customers/{customerId}/collections", new RecordCustomerCollectionCommand
        {
            CustomerId = customerId, Amount = 10m, PaymentMethod = PaymentMethod.Cash
        });
        noAccount.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await noAccount.Content.ReadAsStringAsync()).ShouldContain("kasa veya banka");

        var card = await client.PostAsJsonAsync($"/api/Customers/{customerId}/collections", new RecordCustomerCollectionCommand
        {
            CustomerId = customerId, Amount = 200m, PaymentMethod = PaymentMethod.Card, BankAccountId = bank.Id
        });
        card.StatusCode.ShouldBe(HttpStatusCode.OK, await card.Content.ReadAsStringAsync());
        (await card.Content.ReadFromJsonAsync<CustomerBalanceDto>())!.Balance.ShouldBe(300m);

        var payment = await client.PostAsJsonAsync($"/api/Suppliers/{supplierId}/payments", new RecordSupplierPaymentCommand
        {
            SupplierId = supplierId, Amount = 120m, PaymentMethod = PaymentMethod.Cash, CashAccountId = cash.Id
        });
        payment.StatusCode.ShouldBe(HttpStatusCode.OK, await payment.Content.ReadAsStringAsync());
        (await payment.Content.ReadFromJsonAsync<SupplierBalanceDto>())!.Balance.ShouldBe(180m);

        var documents = (await client.GetFromJsonAsync<List<FinanceDocumentListItemDto>>("/api/FinanceDocuments"))!;
        documents.Select(d => d.DocumentType).OrderBy(t => t).ShouldBe(
            [FinanceDocumentType.Payment, FinanceDocumentType.IncomingTransfer, FinanceDocumentType.Opening, FinanceDocumentType.Opening]);
        documents.ShouldAllBe(d => d.Status == DocumentStatus.Posted);

        (await client.GetFromJsonAsync<List<BankAccountDto>>("/api/BankAccounts"))!.Single().Balance.ShouldBe(200m);
        (await client.GetFromJsonAsync<List<CashAccountDto>>("/api/CashAccounts"))!.Single().Balance.ShouldBe(-120m);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.CustomerLedgerEntries.Where(e => e.CustomerId == customerId).ShouldAllBe(e => e.FinanceDocumentId != null);
        db.SupplierLedgerEntries.Where(e => e.SupplierId == supplierId).ShouldAllBe(e => e.FinanceDocumentId != null);
        db.CustomerLedgerEntries.Single(e => e.CustomerId == customerId && e.EntryType == CustomerLedgerEntryType.Collection)
            .PaymentMethod.ShouldBe(PaymentMethod.Card);
    }

    [Test]
    public async Task ExpenseCardsRequireFinanceRole()
    {
        using var clerk = await _factory.LoginAsAsync("StockClerk");

        (await clerk.GetAsync("/api/ExpenseCards")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await clerk.GetAsync("/api/ExpenseCards/form")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await clerk.PostAsJsonAsync("/api/ExpenseCards", new SaveExpenseCardCommand { Name = "Kira" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await clerk.PutAsJsonAsync("/api/ExpenseCards/1", new SaveExpenseCardCommand { Name = "Kira" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await clerk.DeleteAsync("/api/ExpenseCards/1")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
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

    private static async Task<ExpenseCardDto> CreateExpenseCardAsync(HttpClient client, string name, decimal vatRate)
    {
        var response = await client.PostAsJsonAsync("/api/ExpenseCards", new SaveExpenseCardCommand { Name = name, PurchaseVatRate = vatRate });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ExpenseCardDto>())!;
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
