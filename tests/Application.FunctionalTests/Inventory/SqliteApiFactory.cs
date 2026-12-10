using System.Net;
using System.Net.Http.Json;
using Tasko.Infrastructure.Identity;
using Tasko.Infrastructure.Marketplaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Tasko.ApiTests;

public class SqliteApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"tasko-api-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Database:Provider", "Sqlite");
        builder.UseSetting("ConnectionStrings:TaskoDb", $"Data Source={_databasePath}");
        builder.UseSetting("PayTR:AllowDemoPayments", "true");
        // Testler varsayılan yönetici parolasıyla çalışır; zorunlu değişim ayrı testte açılır.
        builder.UseSetting("Seed:RequireAdminPasswordChange", "false");
        // Geliştiricinin User Secrets yönetici hesabı testlere sızmaz; testler varsayılan hesapla çalışır.
        builder.UseSetting("Seed:AdminEmail", "");
        builder.UseSetting("Seed:AdminPassword", "");
        builder.ConfigureServices(services =>
        {
            var hosted = services
                .Where(service => service.ServiceType == typeof(IHostedService) && service.ImplementationType == typeof(MarketplaceSyncWorker))
                .ToList();
            foreach (var service in hosted)
            {
                services.Remove(service);
            }
        });
    }

    /// <summary>
    /// Verilen rollerle yeni bir panel kullanıcısı oluşturur ve cookie ile oturum açmış istemci döndürür.
    /// Rol verilmezse rolsüz (yalnızca kimliği doğrulanmış) kullanıcıdır.
    /// </summary>
    public async Task<HttpClient> LoginAsAsync(params string[] roles)
    {
        var email = $"rbac-{Guid.NewGuid():N}@local";
        const string password = "Rbac-Test-1234!";

        using (var scope = Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = email, Email = email };
            (await users.CreateAsync(user, password)).Succeeded.ShouldBeTrue();
            if (roles.Length > 0)
            {
                (await users.AddToRolesAsync(user, roles)).Succeeded.ShouldBeTrue();
            }
        }

        var client = CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, AllowAutoRedirect = false });
        var login = await client.PostAsJsonAsync("/api/Users/login?useCookies=true", new { email, password });
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        return client;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            try
            {
                if (File.Exists(_databasePath))
                {
                    File.Delete(_databasePath);
                }
            }
            catch (IOException)
            {
            }
        }
    }
}
