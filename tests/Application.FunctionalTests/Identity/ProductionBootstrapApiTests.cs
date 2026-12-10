using System.Net;
using System.Net.Http.Json;
using Tasko.Domain.Constants;
using Tasko.Infrastructure.Data;
using Tasko.Infrastructure.Identity;
using Tasko.Infrastructure.Marketplaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Tasko.ApiTests;

/// <summary>Sprint 7.14: canlı ortamda geliştirme seed'i çalışmaz; ilk kurulum Yönetici'yi ayardan açar.</summary>
public class ProductionBootstrapApiTests
{
    private const string AdminEmail = "patron@firma.test";
    private const string AdminPassword = "Kurulum-Gecici-1";
    private string _databasePath = null!;

    [SetUp]
    public void SetUp()
    {
        _databasePath = Path.Combine(Path.GetTempPath(), $"tasko-prod-{Guid.NewGuid():N}.db");
        // Canlıda migration'lar uygulama dışında uygulanır; test aynı şemayı önceden kurar.
        using var context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite($"Data Source={_databasePath}")
            .Options);
        context.Database.EnsureCreated();
    }

    [TearDown]
    public void TearDown()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_databasePath);
    }

    [Test]
    public async Task FirstAdministratorComesFromSettingsAndMustChangeThePassword()
    {
        await using var factory = new ProductionFactory(_databasePath, AdminEmail, AdminPassword);
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, AllowAutoRedirect = false });

        var login = await client.PostAsJsonAsync("/api/Users/login?useCookies=true", new { email = AdminEmail, password = AdminPassword });
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync("/api/Customers")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var changed = await client.PostAsJsonAsync("/api/Staff/me/password", new { currentPassword = AdminPassword, newPassword = "Kalici-Parola-2" });
        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent, await changed.Content.ReadAsStringAsync());
        (await client.GetAsync("/api/Customers")).StatusCode.ShouldBe(HttpStatusCode.OK);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Companies.Count().ShouldBe(1);
        db.Warehouses.Select(item => item.Name).ShouldBe(["Merkez Depo"]);
        db.StockCategories.Select(item => item.Code).ShouldBe(["000"]);
        db.StockCards.Count().ShouldBe(0);
        db.Customers.ShouldNotContain(item => item.Name == "Demo Müşteri");
        db.Suppliers.Count().ShouldBe(0);
        db.Users.ShouldNotContain(item => item.UserName == "administrator@localhost");
    }

    [Test]
    public async Task WithoutSettingsNoAdministratorIsCreated()
    {
        await using var factory = new ProductionFactory(_databasePath, null, null);
        factory.CreateClient().Dispose();

        (await AdministratorsAsync(factory)).ShouldBeEmpty();
    }

    [Test]
    public async Task AnExistingAdministratorIsNeverReplaced()
    {
        await using (var first = new ProductionFactory(_databasePath, AdminEmail, AdminPassword))
        {
            first.CreateClient().Dispose();
        }

        await using var second = new ProductionFactory(_databasePath, "baska@firma.test", "Baska-Parola-1");
        second.CreateClient().Dispose();

        (await AdministratorsAsync(second)).ShouldBe([AdminEmail]);
        using var scope = second.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Companies.Count().ShouldBe(1);
    }

    private static async Task<List<string?>> AdministratorsAsync(WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return (await users.GetUsersInRoleAsync(Roles.Administrator)).Select(user => user.Email).ToList();
    }

    private sealed class ProductionFactory(string databasePath, string? adminEmail, string? adminPassword) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(Environments.Production);
            builder.UseSetting("Database:Provider", "Sqlite");
            builder.UseSetting("ConnectionStrings:TaskoDb", $"Data Source={databasePath}");
            builder.UseSetting(ProductionBootstrap.AdminEmailKey, adminEmail ?? string.Empty);
            builder.UseSetting(ProductionBootstrap.AdminPasswordKey, adminPassword ?? string.Empty);
            builder.ConfigureServices(services =>
            {
                foreach (var service in services
                    .Where(item => item.ServiceType == typeof(IHostedService) && item.ImplementationType == typeof(MarketplaceSyncWorker))
                    .ToList())
                {
                    services.Remove(service);
                }
            });
        }
    }
}
