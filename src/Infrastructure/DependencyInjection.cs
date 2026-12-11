using Microsoft.AspNetCore.DataProtection;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Infrastructure.Data;
using Tasko.Infrastructure.EArchive;
using Tasko.Infrastructure.Marketplaces;
using Tasko.Infrastructure.Orders;
using Tasko.Infrastructure.Payments;
using Tasko.Infrastructure.Sales;
using Tasko.Application.Common.Logging;
using Tasko.Infrastructure.Data.Interceptors;
using Tasko.Infrastructure.Logging;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Tasko.Infrastructure.Identity;
using Tasko.Infrastructure.Inventory;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Microsoft.Extensions.DependencyInjection;

public static class DependencyInjection
{
    public static void AddInfrastructureServices(this IHostApplicationBuilder builder)
    {
        var connectionString = builder.Configuration.GetConnectionString(Services.Database);
        Guard.Against.Null(connectionString, message: $"Connection string '{Services.Database}' not found.");

        builder.Services.AddScoped<ISaveChangesInterceptor, AuditableEntityInterceptor>();
        builder.Services.AddScoped<ISaveChangesInterceptor, DispatchDomainEventsInterceptor>();
        // Sistem logları ve işlem geçmişi: yazıcılar taze scope kullanır, yakalayıcı commit sonrası yazar.
        builder.Services.TryAddScoped<IAuditContext, NullAuditContext>();
        builder.Services.AddSingleton<ISystemLogWriter, EfSystemLogWriter>();
        builder.Services.AddScoped<AuditTrail>();
        builder.Services.AddScoped<IAuditTrail>(provider => provider.GetRequiredService<AuditTrail>());
        builder.Services.AddScoped<ISaveChangesInterceptor, AuditTrailInterceptor>();
        builder.Services.Configure<SystemLogCleanupOptions>(builder.Configuration.GetSection(SystemLogCleanupOptions.SectionName));
        builder.Services.AddSingleton<LogCleanupBackgroundService>();
        builder.Services.AddHostedService(provider => provider.GetRequiredService<LogCleanupBackgroundService>());

        var provider = builder.Configuration["Database:Provider"] ?? "SqlServer";
        var useSqlite = string.Equals(provider, "Sqlite", StringComparison.OrdinalIgnoreCase);

        builder.Services.AddDbContext<ApplicationDbContext>((sp, options) =>
        {
            options.AddInterceptors(sp.GetServices<ISaveChangesInterceptor>());
            if (useSqlite)
            {
                options.UseSqlite(connectionString);
            }
            else
            {
                options.UseSqlServer(connectionString);
            }

        });

        if (!useSqlite)
        {
            builder.EnrichSqlServerDbContext<ApplicationDbContext>();
        }

        builder.Services.AddScoped<IApplicationDbContext>(provider => provider.GetRequiredService<ApplicationDbContext>());
        builder.Services.Configure<MarketplaceEndpointOptions>(builder.Configuration.GetSection(MarketplaceEndpointOptions.SectionName));
        builder.Services.AddHttpClient(TrendyolMarketplaceProvider.HttpClientName);
        builder.Services.AddHttpClient(HepsiburadaMarketplaceProvider.HttpClientName);
        builder.Services.AddHttpClient(CiceksepetiMarketplaceProvider.HttpClientName);
        builder.Services.AddScoped<IMarketplaceStockQueue, MarketplaceStockQueue>();
        builder.Services.AddScoped<IMarketplaceProvider, TrendyolMarketplaceProvider>();
        builder.Services.AddScoped<IMarketplaceProvider, HepsiburadaMarketplaceProvider>();
        builder.Services.AddScoped<IMarketplaceProvider, CiceksepetiMarketplaceProvider>();
        builder.Services.AddScoped<IMarketplaceSyncService, MarketplaceSyncService>();
        builder.Services.AddScoped<IOrderExcelWorkbook, ClosedXmlOrderWorkbook>();
        builder.Services.AddScoped<IStockEntryWorkbook, ClosedXmlStockEntryWorkbook>();
        builder.Services.AddScoped<IPartyCardWorkbook, Tasko.Infrastructure.Parties.ClosedXmlPartyCardWorkbook>();
        builder.Services.AddScoped<IB2CCatalogWorkbook, ClosedXmlB2CCatalogWorkbook>();
        builder.Services.AddScoped<IFinanceWorkbook, Tasko.Infrastructure.Finance.ClosedXmlFinanceWorkbook>();
        builder.Services.AddHostedService<MarketplaceSyncWorker>();
        builder.Services.AddHostedService<Tasko.Infrastructure.Payments.CardPaymentExpiryWorker>();
        builder.Services.Configure<EArchiveOptions>(builder.Configuration.GetSection("EArchive"));
        builder.Services.AddHttpClient(TrendyolEArchiveProvider.HttpClientName);
        builder.Services.AddHttpClient(QnbEArchiveProvider.HttpClientName);
        builder.Services.AddHttpClient(ParasutEArchiveProvider.HttpClientName);
        builder.Services.AddScoped<IEArchiveInvoiceProvider, TrendyolEArchiveProvider>();
        builder.Services.AddScoped<IEArchiveInvoiceProvider, QnbEArchiveProvider>();
        builder.Services.AddScoped<IEArchiveInvoiceProvider, ParasutEArchiveProvider>();
        builder.Services.AddSingleton<IEArchiveProviderCatalog, EArchiveProviderCatalog>();
        builder.Services.AddSingleton<IInvoiceFileStore, LocalInvoiceFileStore>();
        builder.Services.Configure<PayTrOptions>(builder.Configuration.GetSection(PayTrOptions.SectionName));
        builder.Services.AddHttpClient<ICardPaymentGateway, PayTrPaymentGateway>(client => client.Timeout = TimeSpan.FromSeconds(20));

        builder.Services.AddScoped<ApplicationDbContextInitialiser>();
        builder.Services.AddScoped<ProductionBootstrap>();

        builder.Services.AddAuthentication(options =>
            {
                options.DefaultScheme = IdentityConstants.ApplicationScheme;
                options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
            })
            .AddIdentityCookies();

        // /api altındaki uçlar (dosya döndürenler dahil) yönlendirme yerine 401/403 döner.
        builder.Services.ConfigureApplicationCookie(options =>
        {
            options.Events.OnRedirectToLogin = context => ApiAwareRedirect(context, StatusCodes.Status401Unauthorized);
            options.Events.OnRedirectToAccessDenied = context => ApiAwareRedirect(context, StatusCodes.Status403Forbidden);
        });

        var authorization = builder.Services.AddAuthorizationBuilder()
            .AddPolicy(AuthorizationPolicies.Authenticated, policy => policy.RequireAuthenticatedUser());
        foreach (var (name, roles) in AuthorizationPolicies.RoleSetPolicies())
        {
            authorization.AddPolicy(name, policy => policy.RequireRole(roles));
        }

        builder.Services
            .AddIdentityCore<ApplicationUser>()
            .AddRoles<IdentityRole>()
            .AddClaimsPrincipalFactory<TaskoUserClaimsPrincipalFactory>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders()
            .AddApiEndpoints();

        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<IPortalPasswordHasher, PortalPasswordHasher>();
        var dataProtection = builder.Services.AddDataProtection().SetApplicationName("Tasko");
        // Derleme sırasındaki OpenAPI üretimi (GetDocument.Insider) veritabanına bağlanmamalı.
        if (System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name != "GetDocument.Insider")
        {
            dataProtection.PersistKeysToDbContext<ApplicationDbContext>();
        }

        builder.Services.AddSingleton<ISecretProtector, SecretProtector>();
        builder.Services.AddSingleton<IStorefrontCustomerSession, StorefrontCustomerSession>();
        builder.Services.AddTransient<IIdentityService, IdentityService>();
        builder.Services.AddScoped<IStaffAccountService, StaffAccountService>();
    }

    private static Task ApiAwareRedirect(RedirectContext<CookieAuthenticationOptions> context, int apiStatusCode)
    {
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            context.Response.StatusCode = apiStatusCode;
        }
        else
        {
            context.Response.Redirect(context.RedirectUri);
        }

        return Task.CompletedTask;
    }
}
