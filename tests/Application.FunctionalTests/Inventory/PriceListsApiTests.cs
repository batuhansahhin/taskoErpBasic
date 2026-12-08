using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using NUnit.Framework;
using Shouldly;
using Tasko.Application.Inventory.PriceLists;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Domain.Enums;

namespace Tasko.ApiTests;

public class PriceListsApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public void TearDown() => _factory.Dispose();

    [Test]
    public async Task PriceListsSupportCreateUpdateCopyWithPercentAndDelete()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var cardId = lookups!.StockCards.First().Id;

        var createResp = await client.PostAsJsonAsync("/api/PriceLists", new
        {
            code = "SATIS-2026",
            name = "2026 Genel Satış Listesi",
            kind = "Sales",
            validFrom = "2026-01-01",
            validTo = "2026-12-31",
            isActive = true,
            description = "Standart liste",
            items = new[]
            {
                new { stockCardId = cardId, unitPrice = 100m, discountRate = 5m }
            }
        });
        createResp.StatusCode.ShouldBe(HttpStatusCode.Created, await createResp.Content.ReadAsStringAsync());
        var listId = await createResp.Content.ReadFromJsonAsync<int>();

        var salesLists = await client.GetFromJsonAsync<List<PriceListSummaryDto>>("/api/PriceLists?kind=Sales");
        salesLists!.ShouldContain(x => x.Id == listId && x.Code == "SATIS-2026" && x.ItemCount == 1);

        var purchaseLists = await client.GetFromJsonAsync<List<PriceListSummaryDto>>("/api/PriceLists?kind=Purchase");
        purchaseLists!.ShouldNotContain(x => x.Id == listId);

        var updateResp = await client.PutAsJsonAsync($"/api/PriceLists/{listId}", new
        {
            name = "2026 Güncel Satış Listesi",
            validFrom = "2026-01-01",
            validTo = "2026-12-31",
            isActive = true,
            description = "Güncellendi",
            items = new[]
            {
                new { stockCardId = cardId, unitPrice = 120m, discountRate = 7.5m }
            }
        });
        updateResp.StatusCode.ShouldBe(HttpStatusCode.NoContent, await updateResp.Content.ReadAsStringAsync());

        var copyResp = await client.PostAsJsonAsync($"/api/PriceLists/{listId}/copy", new
        {
            newCode = "SATIS-2027",
            newName = "2027 Zamlı Satış Listesi",
            adjustmentPercent = 10m,
            validFrom = "2027-01-01",
            validTo = "2027-12-31"
        });
        copyResp.StatusCode.ShouldBe(HttpStatusCode.Created, await copyResp.Content.ReadAsStringAsync());
        var copyId = await copyResp.Content.ReadFromJsonAsync<int>();

        var copyDetail = await client.GetFromJsonAsync<PriceListDetailDto>($"/api/PriceLists/{copyId}");
        copyDetail!.Code.ShouldBe("SATIS-2027");
        copyDetail.Kind.ShouldBe(PriceKind.Sales);
        copyDetail.Items.Single().UnitPrice.ShouldBe(132m);
        copyDetail.Items.Single().DiscountRate.ShouldBe(7.5m);

        var deleteResp = await client.DeleteAsync($"/api/PriceLists/{copyId}");
        deleteResp.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private async Task<HttpClient> LoginAsync()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            HandleCookies = true,
            AllowAutoRedirect = false
        });

        var response = await client.PostAsJsonAsync(
            "/api/Users/login?useCookies=true",
            new { email = "administrator@localhost", password = "Administrator1!" });

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new Exception($"Login failed: {(int)response.StatusCode} {body}");
        }

        return client;
    }
}
