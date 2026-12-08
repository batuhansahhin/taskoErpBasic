using System.Net;
using System.Net.Http.Json;
using Tasko.Domain.Constants;
using Tasko.Application.Sales.Storefront.Commands.ManageB2CIntegration;
using Tasko.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

/// <summary>Sprint 1.6: B2C API anahtarı yalnızca özet olarak saklanır ve bir kez gösterilir.</summary>
public class B2CApiKeyApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task KeyIsShownOnceStoredHashedAndCheckedOnExternalCalls()
    {
        using var panel = await _factory.LoginAsAsync(Roles.B2CManager);
        var rotate = await panel.PutAsJsonAsync("/api/B2CAdmin/integration", new UpdateB2CIntegrationCommand
        {
            IsStorefrontActive = true,
            SyncIntervalMinutes = 60,
            RotateApiKey = true
        });
        rotate.StatusCode.ShouldBe(HttpStatusCode.OK);
        var created = await rotate.Content.ReadFromJsonAsync<B2CIntegrationDto>();
        var apiKey = created!.ApiKey!;
        apiKey.ShouldNotBeNullOrWhiteSpace();
        created.ApiKeyMasked.ShouldEndWith(apiKey[^4..]);

        var reread = await panel.GetFromJsonAsync<B2CIntegrationDto>("/api/B2CAdmin/integration");
        reread!.ApiKey.ShouldBeNull();
        reread.HasApiKey.ShouldBeTrue();
        reread.ApiKeyMasked.ShouldNotBeNull().ShouldNotContain(apiKey);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var row = await db.B2CIntegrationConfigs.AsNoTracking().SingleAsync();
            row.ApiKeyHash.ShouldNotBeNull().ShouldNotContain(apiKey, Case.Insensitive);
            row.ApiKeyHash!.Length.ShouldBe(64);
        }

        (await CallSchemaAsync(apiKey)).ShouldBe(HttpStatusCode.OK);
        (await CallSchemaAsync(apiKey[..^1] + (apiKey[^1] == '0' ? '1' : '0'))).ShouldBe(HttpStatusCode.Unauthorized);
        (await CallSchemaAsync(null)).ShouldBe(HttpStatusCode.Unauthorized);

        var second = await (await panel.PutAsJsonAsync("/api/B2CAdmin/integration", new UpdateB2CIntegrationCommand
        {
            IsStorefrontActive = true,
            SyncIntervalMinutes = 60,
            RotateApiKey = true
        })).Content.ReadFromJsonAsync<B2CIntegrationDto>();
        second!.ApiKey.ShouldNotBe(apiKey);
        (await CallSchemaAsync(apiKey)).ShouldBe(HttpStatusCode.Unauthorized);
        (await CallSchemaAsync(second.ApiKey)).ShouldBe(HttpStatusCode.OK);
    }

    private async Task<HttpStatusCode> CallSchemaAsync(string? apiKey)
    {
        using var client = _factory.CreateClient();
        if (apiKey is not null)
        {
            client.DefaultRequestHeaders.Add("X-B2C-Api-Key", apiKey);
        }

        return (await client.GetAsync("/api/b2c-integration/schema-info")).StatusCode;
    }
}
