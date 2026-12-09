using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Finance.BankAccounts;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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
    public async Task NewBankAccountTakesCodeFromSeriesAndCategory10201()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var form = await client.GetFromJsonAsync<BankAccountFormDto>("/api/BankAccounts/form");
        form!.NextCode.ShouldBe("102.01-0001");
        form.AccountCategory.ShouldBe("102.01");

        var created = await CreateAsync(client, "Ana Vadesiz", ValidIban);
        created.Code.ShouldBe("102.01-0001");
        created.AccountCategory.ShouldBe("102.01");
        created.Iban.ShouldBe(ValidIban);
        created.IsEDocument.ShouldBeFalse();
        created.IsLocked.ShouldBeFalse();
    }

    [Test]
    public async Task IbanIsNormalizedAndStoredOnce()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var created = await CreateAsync(client, "Boşluklu", "tr33 0006 1005 1978 6457 8413 26");
        created.Iban.ShouldBe(ValidIban);

        var duplicate = await client.PostAsJsonAsync("/api/BankAccounts", new SaveBankAccountCommand
        {
            Name = "Aynı IBAN",
            BankName = "Garanti",
            Iban = ValidIban,
            AccountType = BankAccountType.Checking
        });
        duplicate.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task InvalidIbanAndNonCheckingAccountTypesAreRejected()
    {
        using var client = await _factory.LoginAsAsync("Finance");

        var badIban = await client.PostAsJsonAsync("/api/BankAccounts", new SaveBankAccountCommand
        {
            Name = "Hatalı",
            BankName = "Garanti",
            Iban = "TR330006100519786457841327",
            AccountType = BankAccountType.Checking
        });
        badIban.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        foreach (var type in new[] { BankAccountType.Savings, BankAccountType.Credit })
        {
            var response = await client.PostAsJsonAsync("/api/BankAccounts", new SaveBankAccountCommand
            {
                Name = "Vadeli",
                BankName = "Garanti",
                Iban = ValidIban,
                AccountType = type
            });
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }
    }

    [Test]
    public async Task AccountWithMovementCannotChangeTypeOrIbanOrBeDeleted()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var created = await CreateAsync(client, "Kilitli", ValidIban);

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

        var changedIban = await client.PutAsJsonAsync($"/api/BankAccounts/{created.Id}", new SaveBankAccountCommand
        {
            Code = created.Code,
            Name = "Kilitli",
            BankName = "Garanti",
            Iban = OtherIban,
            AccountType = BankAccountType.Checking
        });
        changedIban.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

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
            BankName = "Garanti",
            Iban = ValidIban,
            AccountType = BankAccountType.Checking
        })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static async Task<BankAccountDto> CreateAsync(HttpClient client, string name, string iban)
    {
        var response = await client.PostAsJsonAsync("/api/BankAccounts", new SaveBankAccountCommand
        {
            Name = name,
            BankName = "Garanti",
            Iban = iban,
            AccountType = BankAccountType.Checking
        });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<BankAccountDto>())!;
    }
}
