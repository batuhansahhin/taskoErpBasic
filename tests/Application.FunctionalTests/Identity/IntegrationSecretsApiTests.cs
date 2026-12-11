using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Constants;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

/// <summary>Sprint 1.9: pazaryeri ve e-arşiv sırları veritabanında şifreli, ekranda maskeli.</summary>
public class IntegrationSecretsApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new EArchiveEnabledFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task MarketplaceSecretsAreEncryptedAtRestAndMaskedOnRead()
    {
        using var client = await _factory.LoginAsAsync(Roles.Administrator);
        var created = await client.PostAsJsonAsync("/api/marketplace-credentials", Body("plain-key-1234", "plain-secret-5678"));
        var body = await created.Content.ReadAsStringAsync();
        created.StatusCode.ShouldBe(HttpStatusCode.OK, body);
        var id = int.Parse(body);

        await AssertStoredAsync(id, "plain-key-1234", "plain-secret-5678");

        var rows = await client.GetFromJsonAsync<JsonElement[]>("/api/marketplace-credentials");
        var row = rows!.Single(item => item.GetProperty("id").GetInt32() == id);
        var maskedKey = row.GetProperty("apiKey").GetString()!;
        var maskedSecret = row.GetProperty("apiSecret").GetString()!;
        maskedKey.ShouldEndWith("1234");
        maskedKey.ShouldNotContain("plain");
        maskedSecret.ShouldEndWith("5678");
        maskedSecret.ShouldNotContain("plain");

        // Ekrandan maskeli değerler geri gönderilirse kayıtlı sırlar korunur.
        var updated = await client.PutAsJsonAsync($"/api/marketplace-credentials/{id}", Body(maskedKey, maskedSecret, id));
        updated.StatusCode.ShouldBe(HttpStatusCode.OK, await updated.Content.ReadAsStringAsync());
        await AssertStoredAsync(id, "plain-key-1234", "plain-secret-5678");
    }

    [Test]
    public async Task EArchiveSecretsAreEncryptedAtRestAndMaskedOnRead()
    {
        using var client = await _factory.LoginAsAsync(Roles.Finance);
        var saved = await client.PutAsJsonAsync("/api/e-archive-invoices/credentials", new
        {
            provider = "TrendyolEFaturam",
            baseUrl = "https://earsiv.example",
            apiKey = "ear-key-abcd",
            apiSecret = "ear-secret-wxyz",
            companyOrSupplierId = "999"
        });
        saved.IsSuccessStatusCode.ShouldBeTrue(await saved.Content.ReadAsStringAsync());

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var secrets = scope.ServiceProvider.GetRequiredService<ISecretProtector>();
            var stored = await db.EArchiveCredentials.AsNoTracking().SingleAsync();
            stored.ApiKey.ShouldStartWith(ISecretProtector.Prefix);
            stored.ApiSecret.ShouldNotContain("ear-secret");
            secrets.Unprotect(stored.ApiSecret).ShouldBe("ear-secret-wxyz");
        }

        var listed = await client.GetFromJsonAsync<JsonElement[]>("/api/e-archive-invoices/credentials");
        var trendyol = listed!.Single(item => item.GetProperty("provider").GetString() == "TrendyolEFaturam");
        trendyol.GetProperty("apiKey").GetString().ShouldNotBe("ear-key-abcd");
        trendyol.GetProperty("apiSecret").GetString()!.ShouldEndWith("wxyz");
        trendyol.GetProperty("apiSecret").GetString()!.ShouldNotContain("secret");
    }

    [Test]
    public async Task LegacyPlaintextRowsAreEncryptedOnStartupSeed()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var companyId = await db.Companies.Select(item => item.Id).SingleAsync();
        db.MarketplaceCredentials.Add(new MarketplaceCredential
        {
            CompanyId = companyId,
            Channel = SalesChannel.Trendyol,
            StoreName = "Eski Mağaza",
            SupplierOrMerchantId = "1",
            ApiKey = "legacy-key",
            ApiSecret = "legacy-secret"
        });
        await db.SaveChangesAsync();

        await scope.ServiceProvider.GetRequiredService<ApplicationDbContextInitialiser>().ProtectLegacySecretsAsync();

        var secrets = scope.ServiceProvider.GetRequiredService<ISecretProtector>();
        var row = await db.MarketplaceCredentials.AsNoTracking().SingleAsync(item => item.StoreName == "Eski Mağaza");
        row.ApiKey.ShouldStartWith(ISecretProtector.Prefix);
        secrets.Unprotect(row.ApiKey).ShouldBe("legacy-key");
        secrets.Unprotect(row.ApiSecret).ShouldBe("legacy-secret");
    }

    private static object Body(string apiKey, string apiSecret, int id = 0) => new
    {
        id,
        channel = "Trendyol",
        storeName = "Şifreli Mağaza",
        supplierOrMerchantId = "123456",
        apiKey,
        apiSecret,
        isActive = false,
        isSandbox = true
    };

    private async Task AssertStoredAsync(int id, string plainKey, string plainSecret)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var secrets = scope.ServiceProvider.GetRequiredService<ISecretProtector>();
        var stored = await db.MarketplaceCredentials.AsNoTracking().SingleAsync(item => item.Id == id);
        stored.ApiKey.ShouldNotBe(plainKey);
        stored.ApiSecret.ShouldNotContain(plainSecret);
        stored.ApiSecret.ShouldStartWith(ISecretProtector.Prefix);
        secrets.Unprotect(stored.ApiKey).ShouldBe(plainKey);
        secrets.Unprotect(stored.ApiSecret).ShouldBe(plainSecret);
    }
}
