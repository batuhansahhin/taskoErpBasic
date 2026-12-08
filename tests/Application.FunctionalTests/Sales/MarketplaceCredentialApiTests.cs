using System.Net;
using System.Net.Http.Json;
using System.Text;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

public class MarketplaceCredentialApiTests
{
    private MarketplaceHttpFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new MarketplaceHttpFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task SameChannelAcceptsTwoStores()
    {
        using var client = await LoginAsync();
        var first = await CreateAsync(client, "Trendyol Bir", "111111", "key-one", "secret-one");
        var second = await CreateAsync(client, "Trendyol İki", "222222", "key-two", "secret-two");
        first.ShouldBeGreaterThan(0);
        second.ShouldBeGreaterThan(first);

        var rows = await client.GetFromJsonAsync<CredentialRow[]>("/api/marketplace-credentials");
        var trendyol = rows!.Where(item => item.Channel == SalesChannel.Trendyol).ToList();
        trendyol.Count.ShouldBe(2);
        trendyol.Select(item => item.StoreName).ShouldBe(["Trendyol Bir", "Trendyol İki"], ignoreOrder: true);
        trendyol.ShouldAllBe(item => item.Channel == SalesChannel.Trendyol);
    }

    [Test]
    public async Task UnauthorizedAndForbiddenAreLoggedInTurkish()
    {
        using var client = await LoginAsync();
        var unauthorizedId = await CreateAsync(client, "Yetkisiz Mağaza", "333333", "key-401", "secret-401");
        var forbiddenId = await CreateAsync(client, "Yasak Mağaza", "444444", "key-403", "secret-403");

        _factory.Stub.Handler = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            Content = new StringContent("{\"message\":\"bad credentials\"}", Encoding.UTF8, "application/json")
        };
        var unauthorized = await client.PostAsync($"/api/marketplace-credentials/{unauthorizedId}/test", content: null);
        unauthorized.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await unauthorized.Content.ReadAsStringAsync()).ShouldContain("Kimlik doğrulanamadı");

        _factory.Stub.Handler = _ => new HttpResponseMessage(HttpStatusCode.Forbidden)
        {
            Content = new StringContent("{\"message\":\"user agent\"}", Encoding.UTF8, "application/json")
        };
        var forbidden = await client.PostAsync($"/api/marketplace-credentials/{forbiddenId}/test", content: null);
        forbidden.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await forbidden.Content.ReadAsStringAsync()).ShouldContain("Erişim reddedildi");

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var logs = db.IntegrationLogs.OrderBy(item => item.Id).ToList();
        logs.Count.ShouldBe(2);
        logs.ShouldAllBe(item => item.IsSuccess == false && item.OperationType == MarketplaceOperationType.ConnectionTest && item.Channel == SalesChannel.Trendyol);
        logs[0].FriendlyMessage.ShouldContain("Kimlik doğrulanamadı");
        (logs[0].TechnicalDetail ?? string.Empty).ShouldContain("401");
        logs[0].StoreName.ShouldBe("Yetkisiz Mağaza");
        logs[1].FriendlyMessage.ShouldContain("Erişim reddedildi");
        (logs[1].TechnicalDetail ?? string.Empty).ShouldContain("403");
        logs[1].StoreName.ShouldBe("Yasak Mağaza");

        var listed = await client.GetFromJsonAsync<LogRow[]>("/api/integration-logs?channel=Trendyol&succeeded=false");
        listed!.Length.ShouldBe(2);
        listed[0].FriendlyMessage.ShouldContain("Erişim reddedildi");
        listed[0].TechnicalDetail.ShouldContain("403");
        listed[1].FriendlyMessage.ShouldContain("Kimlik doğrulanamadı");
        listed[1].TechnicalDetail.ShouldContain("401");

        var turkeyToday = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(3)).DateTime);
        var dated = await client.GetFromJsonAsync<LogRow[]>($"/api/integration-logs?date={turkeyToday:yyyy-MM-dd}&succeeded=false");
        dated!.Length.ShouldBe(2);
        dated.ShouldContain(item => item.FriendlyMessage.Contains("Kimlik doğrulanamadı") && item.TechnicalDetail.Contains("401"));
        dated.ShouldContain(item => item.FriendlyMessage.Contains("Erişim reddedildi") && item.TechnicalDetail.Contains("403"));
    }

    private static async Task<int> CreateAsync(HttpClient client, string storeName, string supplierId, string apiKey, string apiSecret)
    {
        var response = await client.PostAsJsonAsync("/api/marketplace-credentials", new
        {
            channel = "Trendyol",
            storeName,
            supplierOrMerchantId = supplierId,
            apiKey,
            apiSecret,
            isActive = true,
            isSandbox = true
        });
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, body);
        return int.Parse(body);
    }

    private async Task<HttpClient> LoginAsync()
    {
        var client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            HandleCookies = true,
            AllowAutoRedirect = false
        });
        var response = await client.PostAsJsonAsync(
            "/api/Users/login?useCookies=true",
            new { email = "administrator@localhost", password = "Administrator1!" });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return client;
    }

    private sealed record CredentialRow(int Id, SalesChannel Channel, string StoreName);

    private sealed record LogRow(int Id, string FriendlyMessage, string TechnicalDetail);
}
