using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Finance.CashAccounts;
using Tasko.Domain.Enums;

namespace Tasko.ApiTests;

public class CashAccountApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task NewCashAccountsTakeCodesFromSeriesInCategory10001()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var form = await client.GetFromJsonAsync<CashAccountFormDto>("/api/CashAccounts/form");
        form!.NextCode.ShouldBe("0000000001");
        form.AccountCategory.ShouldBe("100.01");

        var first = await CreateAsync(client, "Merkez Kasa", CashAccountType.Cash);
        var second = await CreateAsync(client, "Garanti Şirket Kartı", CashAccountType.CompanyCreditCard);
        first.Code.ShouldBe("0000000001");
        first.AccountCategory.ShouldBe("100.01");
        first.IsLocked.ShouldBeFalse();
        second.Code.ShouldBe("0000000002");

        var list = await client.GetFromJsonAsync<List<CashAccountDto>>("/api/CashAccounts");
        list!.Select(item => item.Name).ShouldBe(["Merkez Kasa", "Garanti Şirket Kartı"]);
    }

    [Test]
    public async Task CashTypeIsRequiredAndCodeStaysUnique()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var missingType = await client.PostAsJsonAsync("/api/CashAccounts", new SaveCashAccountCommand { Name = "Tipsiz" });
        missingType.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var first = await CreateAsync(client, "Merkez Kasa", CashAccountType.Cash);
        var second = await CreateAsync(client, "Şube Kasa", CashAccountType.Cash);
        var duplicate = await client.PutAsJsonAsync($"/api/CashAccounts/{second.Id}", new SaveCashAccountCommand
        {
            Code = first.Code,
            Name = second.Name,
            AccountType = CashAccountType.Cash
        });
        duplicate.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task CashAccountCanBeEditedAndDeletedBeforeMovements()
    {
        using var client = await _factory.LoginAsAsync("Finance");
        var created = await CreateAsync(client, "Merkez Kasa", CashAccountType.Cash);

        var updated = await client.PutAsJsonAsync($"/api/CashAccounts/{created.Id}", new SaveCashAccountCommand
        {
            Code = "KASA-01",
            Name = "Merkez TL Kasa",
            AccountType = CashAccountType.CompanyCreditCard,
            Description = "Ana kasa",
            IsActive = false
        });
        updated.StatusCode.ShouldBe(HttpStatusCode.OK);
        var dto = await updated.Content.ReadFromJsonAsync<CashAccountDto>();
        dto!.Code.ShouldBe("KASA-01");
        dto.AccountType.ShouldBe(CashAccountType.CompanyCreditCard);
        dto.Description.ShouldBe("Ana kasa");
        dto.IsActive.ShouldBeFalse();

        (await client.DeleteAsync($"/api/CashAccounts/{created.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var list = await client.GetFromJsonAsync<List<CashAccountDto>>("/api/CashAccounts");
        list!.ShouldBeEmpty();
    }

    [Test]
    public async Task StockClerkCannotReadOrCreateCashAccounts()
    {
        using var clerk = await _factory.LoginAsAsync("StockClerk");
        (await clerk.GetAsync("/api/CashAccounts")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await clerk.GetAsync("/api/CashAccounts/form")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await clerk.PostAsJsonAsync("/api/CashAccounts", new SaveCashAccountCommand
        {
            Name = "Kasa",
            AccountType = CashAccountType.Cash
        })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static async Task<CashAccountDto> CreateAsync(HttpClient client, string name, CashAccountType type)
    {
        var response = await client.PostAsJsonAsync("/api/CashAccounts", new SaveCashAccountCommand { Name = name, AccountType = type });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<CashAccountDto>())!;
    }
}
