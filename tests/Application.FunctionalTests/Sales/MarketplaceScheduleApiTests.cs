using System.Net;
using System.Net.Http.Json;
using System.Text;
using Tasko.Application.Common.Interfaces;
using Tasko.Infrastructure.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

public class MarketplaceScheduleApiTests
{
    private MarketplaceHttpFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new MarketplaceHttpFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task DueStoreSyncsAndWaitingStoreStaysUntilNextSyncAt()
    {
        using var client = await LoginAsync();
        var dueId = await CreateAsync(client, "Vakti Gelen", "111111", "key-due", "secret-due");
        var waitingId = await CreateAsync(client, "Vakti Gelmemiş", "222222", "key-wait", "secret-wait");
        var waitingUntil = DateTime.UtcNow.AddHours(2);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var due = db.MarketplaceCredentials.Single(item => item.Id == dueId);
            var waiting = db.MarketplaceCredentials.Single(item => item.Id == waitingId);
            due.NextSyncAt = DateTime.UtcNow.AddMinutes(-5);
            due.SyncIntervalMinutes = 2;
            waiting.NextSyncAt = waitingUntil;
            waiting.SyncIntervalMinutes = 15;
            db.SaveChanges();
        }

        _factory.Stub.Handler = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            Content = new StringContent("{\"message\":\"bad credentials\"}", Encoding.UTF8, "application/json")
        };

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var sync = scope.ServiceProvider.GetRequiredService<IMarketplaceSyncService>();
            await sync.SyncActiveAsync(CancellationToken.None);
            await sync.SyncActiveAsync(CancellationToken.None);
        }

        _factory.Stub.Calls.ShouldContain(call => call.Uri.Contains("111111", StringComparison.Ordinal));
        _factory.Stub.Calls.ShouldNotContain(call => call.Uri.Contains("222222", StringComparison.Ordinal));

        using var verify = _factory.Services.CreateScope();
        var database = verify.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var logs = database.IntegrationLogs.OrderBy(item => item.Id).ToList();
        logs.Count.ShouldBe(1);
        logs[0].MarketplaceCredentialId.ShouldBe(dueId);
        logs[0].StoreName.ShouldBe("Vakti Gelen");
        logs[0].IsSuccess.ShouldBeFalse();
        logs[0].FriendlyMessage.ShouldContain("Sipariş çekilemedi");
        logs[0].FriendlyMessage.ShouldContain("Kimlik doğrulanamadı");
        (logs[0].TechnicalDetail ?? string.Empty).ShouldContain("401");

        var dueStore = database.MarketplaceCredentials.Single(item => item.Id == dueId);
        dueStore.NextSyncAt.ShouldNotBeNull();
        dueStore.NextSyncAt!.Value.ShouldBeGreaterThan(DateTime.UtcNow.AddMinutes(1));
        dueStore.NextSyncAt.Value.ShouldBeLessThan(DateTime.UtcNow.AddMinutes(3));

        var waitingStore = database.MarketplaceCredentials.Single(item => item.Id == waitingId);
        waitingStore.NextSyncAt.ShouldNotBeNull();
        waitingStore.NextSyncAt!.Value.ShouldBe(waitingUntil, TimeSpan.FromSeconds(1));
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
            isSandbox = true,
            syncIntervalMinutes = 2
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
}
