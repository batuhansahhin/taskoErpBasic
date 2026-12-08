using Tasko.Infrastructure.Marketplaces;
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
