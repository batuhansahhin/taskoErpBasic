using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Finance.CashAccounts;
using Tasko.Domain.Enums;

namespace Tasko.ApiTests;

/// <summary>Tahsilat ve ödeme artık kasa veya banka ister; testler ortak "Merkez Kasa" kartını kullanır.</summary>
internal static class FinanceTestData
{
    public static async Task<int> CashAccountIdAsync(HttpClient client)
    {
        var existing = await client.GetFromJsonAsync<List<CashAccountDto>>("/api/CashAccounts");
        if (existing!.FirstOrDefault(item => item.Name == "Merkez Kasa") is { } cash)
        {
            return cash.Id;
        }

        var response = await client.PostAsJsonAsync("/api/CashAccounts", new SaveCashAccountCommand { Name = "Merkez Kasa", AccountType = CashAccountType.Cash });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<CashAccountDto>())!.Id;
    }
}
