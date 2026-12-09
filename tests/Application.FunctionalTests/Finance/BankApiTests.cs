using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Finance.BankAccounts;
using Tasko.Application.Finance.Banks;
using Tasko.Domain.Enums;

namespace Tasko.ApiTests;

public class BankApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task BankIsCreatedWithSeriesCodeAndNormalizedSwift()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        (await client.GetFromJsonAsync<BankFormDto>("/api/Banks/form"))!.NextCode.ShouldBe("BNK-0001");

        var bank = await CreateBankAsync(client, "Garanti BBVA", "tgba tris");
        bank.Code.ShouldBe("BNK-0001");
        bank.SwiftCode.ShouldBe("TGBATRIS");
        bank.AccountCount.ShouldBe(0);
    }

    [Test]
    public async Task InvalidSwiftAndDuplicatesAreRejected()
    {
        using var client = await _factory.LoginAsAsync("Finance");

        (await client.PostAsJsonAsync("/api/Banks", new SaveBankCommand { Name = "Hatalı", SwiftCode = "ABC" }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        await CreateBankAsync(client, "Garanti", "TGBATRIS");
        (await client.PostAsJsonAsync("/api/Banks", new SaveBankCommand { Name = "Garanti", SwiftCode = "ISBKTRIS" }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.PostAsJsonAsync("/api/Banks", new SaveBankCommand { Name = "Başka", SwiftCode = "TGBATRIS" }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task SwiftIsOptionalButUniqueWhenGiven()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var first = await CreateBankAsync(client, "Kodsuz Bir", null);
        var second = await CreateBankAsync(client, "Kodsuz İki", "");
        first.SwiftCode.ShouldBeNull();
        second.SwiftCode.ShouldBeNull();
        second.Code.ShouldBe("BNK-0002");
    }

    [Test]
    public async Task BankWithAccountsCannotBeDeletedButUnusedBankCan()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var used = await CreateBankAsync(client, "Kullanılan", "TGBATRIS");
        var unused = await CreateBankAsync(client, "Boş", "ISBKTRIS");

        (await client.PostAsJsonAsync("/api/BankAccounts", new SaveBankAccountCommand
        {
            Name = "Hesap",
            BankId = used.Id,
            Iban = "TR330006100519786457841326",
            AccountType = BankAccountType.Checking
        })).StatusCode.ShouldBe(HttpStatusCode.Created);

        (await client.DeleteAsync($"/api/Banks/{used.Id}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.DeleteAsync($"/api/Banks/{unused.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var list = await client.GetFromJsonAsync<List<BankDto>>("/api/Banks");
        list!.Single().IsLocked.ShouldBeTrue();
    }

    [Test]
    public async Task ImportAddsTheDefaultBankListWithSwiftAndInactiveBanks()
    {
        using var client = await _factory.LoginAsAsync("Finance");

        var result = await ImportAsync(client);
        result.Imported.ShouldBe(31);
        result.Updated.ShouldBe(0);
        result.Skipped.ShouldBe(0);

        var banks = (await client.GetFromJsonAsync<List<BankDto>>("/api/Banks"))!;
        banks.Count.ShouldBe(31);
        banks.Select(item => item.Code).Distinct().Count().ShouldBe(31);
        banks.Single(item => item.Name == "HALK BANKASI").SwiftCode.ShouldBe("TRHBTR2A");
        banks.Single(item => item.Name == "ALBANK").SwiftCode.ShouldBeNull();
        banks.Single(item => item.Name == "CİTİBANK").IsActive.ShouldBeFalse();
        banks.Count(item => item.SwiftCode is null).ShouldBe(4);

        var again = await ImportAsync(client);
        again.Imported.ShouldBe(0);
        again.Updated.ShouldBe(0);
        again.Skipped.ShouldBe(31);

        var accountForm = await client.GetFromJsonAsync<BankAccountFormDto>("/api/BankAccounts/form");
        accountForm!.Banks.Count.ShouldBe(29);
    }

    [Test]
    public async Task ImportFillsBlankSwiftOfExistingBankButKeepsFilledOnes()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var blank = await CreateBankAsync(client, "DENİZBANK", null);
        var filled = await CreateBankAsync(client, "AKBANK", "AKBKTRIS");
        await CreateBankAsync(client, "ZİRAAT BANKASI", "TCZBTR2AXXX");

        var result = await ImportAsync(client);
        result.Imported.ShouldBe(28);
        result.Updated.ShouldBe(1);
        result.Skipped.ShouldBe(2);

        var banks = (await client.GetFromJsonAsync<List<BankDto>>("/api/Banks"))!;
        banks.Single(item => item.Id == blank.Id).SwiftCode.ShouldBe("DENITRIS");
        banks.Single(item => item.Id == filled.Id).SwiftCode.ShouldBe("AKBKTRIS");
        banks.Single(item => item.Name == "ZİRAAT BANKASI").SwiftCode.ShouldBe("TCZBTR2AXXX");
    }

    [Test]
    public async Task StockClerkCannotReadOrCreateBanks()
    {
        using var clerk = await _factory.LoginAsAsync("StockClerk");
        (await clerk.GetAsync("/api/Banks")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await clerk.PostAsJsonAsync("/api/Banks", new SaveBankCommand { Name = "Banka", SwiftCode = "TGBATRIS" }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await clerk.PostAsync("/api/Banks/import-defaults", null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static async Task<ImportBanksResultDto> ImportAsync(HttpClient client)
    {
        var response = await client.PostAsync("/api/Banks/import-defaults", null);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<ImportBanksResultDto>())!;
    }

    private static async Task<BankDto> CreateBankAsync(HttpClient client, string name, string? swift)
    {
        var response = await client.PostAsJsonAsync("/api/Banks", new SaveBankCommand { Name = name, SwiftCode = swift });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<BankDto>())!;
    }
}
