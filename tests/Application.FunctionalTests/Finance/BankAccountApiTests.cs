using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tasko.Application.Finance.BankAccounts;
using Tasko.Application.Finance.Banks;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;

namespace Tasko.ApiTests;

public class BankAccountApiTests
{
    private const string ValidIban = "TR330006100519786457841326";
    private const string OtherIban = "TR060006100519786457841327";

    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task AccountCodeComesFromTheBanksCategoryAndFormListsNextCodes()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var form = await client.GetFromJsonAsync<BankFormDto>("/api/Banks/form");
        var vadeli = form!.Categories.Single(item => item.Code == "102.02");
        var garanti = await CreateBankAsync(client, "Garanti", "TGBATRIS", form.DefaultCategoryId);
        var isBank = await CreateBankAsync(client, "İş Bankası", "ISBKTRIS", vadeli.Id);

        var accountForm = await client.GetFromJsonAsync<BankAccountFormDto>("/api/BankAccounts/form");
        accountForm!.Banks.Single(item => item.Id == garanti.Id).NextAccountCode.ShouldBe("102.01-0001");
        accountForm.Banks.Single(item => item.Id == isBank.Id).NextAccountCode.ShouldBe("102.02-0001");
        accountForm.Banks.Single(item => item.Id == garanti.Id).SwiftCode.ShouldBe("TGBATRIS");

        var first = await CreateAccountAsync(client, garanti.Id, "Ana", ValidIban);
        first.Code.ShouldBe("102.01-0001");
        first.AccountCategory.ShouldBe("102.01");
        first.BankName.ShouldBe("Garanti");
        first.SwiftCode.ShouldBe("TGBATRIS");
        var second = await CreateAccountAsync(client, isBank.Id, "Vadeli", OtherIban);
        second.Code.ShouldBe("102.02-0001");
    }

    [Test]
    public async Task IbanIsNormalizedAndStoredOnce()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var bank = await CreateDefaultBankAsync(client);
        var created = await CreateAccountAsync(client, bank.Id, "Boşluklu", "tr33 0006 1005 1978 6457 8413 26");
        created.Iban.ShouldBe(ValidIban);

        (await client.PostAsJsonAsync("/api/BankAccounts", new SaveBankAccountCommand
        {
            Name = "Aynı IBAN",
            BankId = bank.Id,
            Iban = ValidIban,
            AccountType = BankAccountType.Checking
        })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task InvalidIbanAndMissingBankAreRejected()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var bank = await CreateDefaultBankAsync(client);

        (await client.PostAsJsonAsync("/api/BankAccounts", new SaveBankAccountCommand
        {
            Name = "Hatalı",
            BankId = bank.Id,
            Iban = "TR330006100519786457841327",
            AccountType = BankAccountType.Checking
        })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        (await client.PostAsJsonAsync("/api/BankAccounts", new SaveBankAccountCommand
        {
            Name = "Bankasız",
            Iban = ValidIban,
            AccountType = BankAccountType.Checking
        })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task SavingsKeepsMaturityAndCreditNeedsALimit()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var bank = await CreateDefaultBankAsync(client);

        var savings = await client.PostAsJsonAsync("/api/BankAccounts", new SaveBankAccountCommand
        {
            Name = "Vadeli",
            BankId = bank.Id,
            Iban = ValidIban,
            AccountType = BankAccountType.Savings,
            MaturityDate = new DateOnly(2027, 6, 30),
            OverdraftLimit = 5000m
        });
        savings.StatusCode.ShouldBe(HttpStatusCode.Created);
        var savingsDto = (await savings.Content.ReadFromJsonAsync<BankAccountDto>())!;
        savingsDto.MaturityDate.ShouldBe(new DateOnly(2027, 6, 30));
        savingsDto.OverdraftLimit.ShouldBeNull();

        (await client.PostAsJsonAsync("/api/BankAccounts", new SaveBankAccountCommand
        {
            Name = "KMH limitsiz",
            BankId = bank.Id,
            Iban = OtherIban,
            AccountType = BankAccountType.Credit
        })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var credit = await client.PostAsJsonAsync("/api/BankAccounts", new SaveBankAccountCommand
        {
            Name = "KMH",
            BankId = bank.Id,
            Iban = OtherIban,
            AccountType = BankAccountType.Credit,
            OverdraftLimit = 25000m,
            MaturityDate = new DateOnly(2027, 6, 30)
        });
        credit.StatusCode.ShouldBe(HttpStatusCode.Created);
        var creditDto = (await credit.Content.ReadFromJsonAsync<BankAccountDto>())!;
        creditDto.OverdraftLimit.ShouldBe(25000m);
        creditDto.MaturityDate.ShouldBeNull();
    }

    [Test]
    public async Task InactiveBankCannotBeChosenForANewAccount()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var form = await client.GetFromJsonAsync<BankFormDto>("/api/Banks/form");
        var bank = await CreateBankAsync(client, "Pasif", "TGBATRIS", form!.DefaultCategoryId);
        (await client.PutAsJsonAsync($"/api/Banks/{bank.Id}", new SaveBankCommand
        {
            Code = bank.Code,
            Name = bank.Name,
            SwiftCode = bank.SwiftCode,
            CardCategoryId = bank.CardCategoryId,
            IsActive = false
        })).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await client.PostAsJsonAsync("/api/BankAccounts", new SaveBankAccountCommand
        {
            Name = "Hesap",
            BankId = bank.Id,
            Iban = ValidIban,
            AccountType = BankAccountType.Checking
        })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var accountForm = await client.GetFromJsonAsync<BankAccountFormDto>("/api/BankAccounts/form");
        accountForm!.Banks.ShouldBeEmpty();
    }

    [Test]
    public async Task AccountWithMovementCannotChangeIbanTypeBankOrBeDeleted()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var bank = await CreateDefaultBankAsync(client);
        var created = await CreateAccountAsync(client, bank.Id, "Kilitli", ValidIban);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.BankTransactions.Add(new BankTransaction
            {
                CompanyId = (await db.Companies.SingleAsync()).Id,
                BankAccountId = created.Id,
                EntryType = BankTransactionType.Opening,
                TransactionDate = DateOnly.FromDateTime(DateTime.Today),
                Amount = 100m
            });
            await db.SaveChangesAsync();
        }

        (await client.PutAsJsonAsync($"/api/BankAccounts/{created.Id}", new SaveBankAccountCommand
        {
            Code = created.Code,
            Name = "Kilitli",
            BankId = bank.Id,
            Iban = OtherIban,
            AccountType = BankAccountType.Checking
        })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var list = await client.GetFromJsonAsync<List<BankAccountDto>>("/api/BankAccounts");
        list!.Single().IsLocked.ShouldBeTrue();
        list!.Single().Iban.ShouldBe(ValidIban);

        (await client.DeleteAsync($"/api/BankAccounts/{created.Id}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task StockClerkCannotReadOrCreateBankAccounts()
    {
        using var clerk = await _factory.LoginAsAsync("StockClerk");
        (await clerk.GetAsync("/api/BankAccounts")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await clerk.PostAsJsonAsync("/api/BankAccounts", new SaveBankAccountCommand
        {
            Name = "Banka",
            BankId = 1,
            Iban = ValidIban,
            AccountType = BankAccountType.Checking
        })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static async Task<BankDto> CreateBankAsync(HttpClient client, string name, string swift, int categoryId)
    {
        var response = await client.PostAsJsonAsync("/api/Banks", new SaveBankCommand { Name = name, SwiftCode = swift, CardCategoryId = categoryId });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<BankDto>())!;
    }

    private static async Task<BankDto> CreateDefaultBankAsync(HttpClient client)
    {
        var form = await client.GetFromJsonAsync<BankFormDto>("/api/Banks/form");
        return await CreateBankAsync(client, "Garanti", "TGBATRIS", form!.DefaultCategoryId);
    }

    private static async Task<BankAccountDto> CreateAccountAsync(HttpClient client, int bankId, string name, string iban)
    {
        var response = await client.PostAsJsonAsync("/api/BankAccounts", new SaveBankAccountCommand
        {
            Name = name,
            BankId = bankId,
            Iban = iban,
            AccountType = BankAccountType.Checking
        });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<BankAccountDto>())!;
    }
}
