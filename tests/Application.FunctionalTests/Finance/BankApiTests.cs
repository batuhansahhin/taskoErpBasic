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
    public async Task FormOffersSeededBankCategoriesWithDefault10201AndSeriesCode()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var form = await client.GetFromJsonAsync<BankFormDto>("/api/Banks/form");
        form!.NextCode.ShouldBe("BNK-0001");
        form.Categories.Select(item => item.Code).ShouldBe(["102", "102.01", "102.02"]);
        form.Categories.Single(item => item.Id == form.DefaultCategoryId).Code.ShouldBe("102.01");
    }

    [Test]
    public async Task BankIsCreatedWithNormalizedSwiftAndChosenCategory()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var form = await client.GetFromJsonAsync<BankFormDto>("/api/Banks/form");
        var vadeli = form!.Categories.Single(item => item.Code == "102.02");

        var response = await client.PostAsJsonAsync("/api/Banks", new SaveBankCommand
        {
            Name = "Garanti BBVA",
            SwiftCode = "tgba tris",
            CardCategoryId = vadeli.Id
        });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var bank = (await response.Content.ReadFromJsonAsync<BankDto>())!;
        bank.Code.ShouldBe("BNK-0001");
        bank.SwiftCode.ShouldBe("TGBATRIS");
        bank.CategoryCode.ShouldBe("102.02");
        bank.AccountCount.ShouldBe(0);
    }

    [Test]
    public async Task InvalidSwiftMissingCategoryAndDuplicatesAreRejected()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var form = await client.GetFromJsonAsync<BankFormDto>("/api/Banks/form");
        var categoryId = form!.DefaultCategoryId;

        (await client.PostAsJsonAsync("/api/Banks", new SaveBankCommand { Name = "Hatalı", SwiftCode = "ABC", CardCategoryId = categoryId }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.PostAsJsonAsync("/api/Banks", new SaveBankCommand { Name = "Kategorisiz", SwiftCode = "TGBATRIS" }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        (await client.PostAsJsonAsync("/api/Banks", new SaveBankCommand { Name = "Garanti", SwiftCode = "TGBATRIS", CardCategoryId = categoryId }))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        (await client.PostAsJsonAsync("/api/Banks", new SaveBankCommand { Name = "Garanti", SwiftCode = "ISBKTRIS", CardCategoryId = categoryId }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.PostAsJsonAsync("/api/Banks", new SaveBankCommand { Name = "Başka", SwiftCode = "TGBATRIS", CardCategoryId = categoryId }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task BankWithAccountsCannotBeDeletedButUnusedBankCan()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var form = await client.GetFromJsonAsync<BankFormDto>("/api/Banks/form");
        var used = await CreateBankAsync(client, "Kullanılan", "TGBATRIS", form!.DefaultCategoryId);
        var unused = await CreateBankAsync(client, "Boş", "ISBKTRIS", form.DefaultCategoryId);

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
    public async Task SwiftIsOptionalButUniqueWhenGiven()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var form = await client.GetFromJsonAsync<BankFormDto>("/api/Banks/form");
        var categoryId = form!.DefaultCategoryId;

        var first = await CreateBankAsync(client, "Kodsuz Bir", null, categoryId);
        var second = await CreateBankAsync(client, "Kodsuz İki", "", categoryId);
        first.SwiftCode.ShouldBeNull();
        second.SwiftCode.ShouldBeNull();
        first.Code.ShouldBe("BNK-0001");
        second.Code.ShouldBe("BNK-0002");
    }

    [Test]
    public async Task ImportAddsTheDefaultBankListOnceWithKnownSwiftAndInactiveBanks()
    {
        using var client = await _factory.LoginAsAsync("Finance");

        var first = await client.PostAsync("/api/Banks/import-defaults", null);
        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        var result = (await first.Content.ReadFromJsonAsync<ImportBanksResultDto>())!;
        result.Imported.ShouldBe(31);
        result.Skipped.ShouldBe(0);

        var banks = (await client.GetFromJsonAsync<List<BankDto>>("/api/Banks"))!;
        banks.Count.ShouldBe(31);
        banks.Select(item => item.Code).Distinct().Count().ShouldBe(31);
        banks.Single(item => item.Name == "GARANTİ BANKASI").SwiftCode.ShouldBe("TGBATRIS");
        banks.Single(item => item.Name == "DENİZBANK").SwiftCode.ShouldBeNull();
        banks.Single(item => item.Name == "CİTİBANK").IsActive.ShouldBeFalse();
        banks.All(item => item.CategoryCode == "102.01").ShouldBeTrue();

        var again = (await (await client.PostAsync("/api/Banks/import-defaults", null)).Content.ReadFromJsonAsync<ImportBanksResultDto>())!;
        again.Imported.ShouldBe(0);
        again.Skipped.ShouldBe(31);

        var accountForm = await client.GetFromJsonAsync<BankAccountFormDto>("/api/BankAccounts/form");
        accountForm!.Banks.Count.ShouldBe(29);
    }

    [Test]
    public async Task StockClerkCannotReadOrCreateBanks()
    {
        using var clerk = await _factory.LoginAsAsync("StockClerk");
        (await clerk.GetAsync("/api/Banks")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await clerk.PostAsJsonAsync("/api/Banks", new SaveBankCommand { Name = "Banka", SwiftCode = "TGBATRIS", CardCategoryId = 1 }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static async Task<BankDto> CreateBankAsync(HttpClient client, string name, string? swift, int categoryId)
    {
        var response = await client.PostAsJsonAsync("/api/Banks", new SaveBankCommand { Name = name, SwiftCode = swift, CardCategoryId = categoryId });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<BankDto>())!;
    }
}
