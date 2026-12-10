using Tasko.Domain.Constants;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Identity;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Tasko.Infrastructure.Data;

public static class ProductionBootstrapExtensions
{
    /// <summary>Her ortamda çalışır; geliştirme seed'inden sonra çağrılırsa hiçbir şey yapmaz.</summary>
    public static async Task BootstrapAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ProductionBootstrap>().RunAsync();
    }
}

/// <summary>
/// Sprint 7.14: canlı ilk kurulum. Roller, boş çekirdek (firma, Merkez Depo, 000 kategorisi) ve
/// Yönetici rolünde kimse yoksa <c>Bootstrap:AdminEmail</c> / <c>Bootstrap:AdminPassword</c> ayarından
/// tek bir Yönetici. Demo veri üretmez; mevcut kayıtlara ve parolalara dokunmaz.
/// </summary>
public class ProductionBootstrap(
    ApplicationDbContext context,
    UserManager<ApplicationUser> users,
    RoleManager<IdentityRole> roles,
    IConfiguration configuration,
    ILogger<ProductionBootstrap> logger)
{
    public const string AdminEmailKey = "Bootstrap:AdminEmail";
    public const string AdminPasswordKey = "Bootstrap:AdminPassword";

    public async Task RunAsync()
    {
        await EnsureRolesAsync(roles);
        await EnsureCoreCompanyAsync();
        await EnsureAdministratorAsync();
    }

    public static async Task EnsureRolesAsync(RoleManager<IdentityRole> roleManager)
    {
        foreach (var roleName in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                await roleManager.CreateAsync(new IdentityRole(roleName));
            }
        }
    }

    private async Task EnsureCoreCompanyAsync()
    {
        if (await context.Companies.AnyAsync())
        {
            return;
        }

        var company = new Company { Code = "001", Name = "Firmam" };
        context.Companies.Add(company);
        await context.SaveChangesAsync();

        context.Warehouses.Add(new Warehouse { CompanyId = company.Id, Code = "MRK", Name = "Merkez Depo" });
        context.StockCategories.Add(new StockCategory
        {
            CompanyId = company.Id,
            Code = "000",
            Name = "Kategorisiz Kartlar",
            CardType = StockCardType.Commercial,
            UnitCode = "AD",
            CanPurchase = true,
            CanSell = true,
            PurchaseVatRate = 20m,
            SalesVatRate = 20m,
            DefaultVatRate = 20m
        });
        await context.SaveChangesAsync();
        logger.LogInformation("İlk kurulum: boş firma, Merkez Depo ve 000 kategorisi oluşturuldu.");
    }

    private async Task EnsureAdministratorAsync()
    {
        if ((await users.GetUsersInRoleAsync(Roles.Administrator)).Count > 0)
        {
            return;
        }

        var email = configuration[AdminEmailKey]?.Trim();
        var password = configuration[AdminPasswordKey];
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
        {
            logger.LogWarning(
                "Yönetici hesabı yok ve {EmailKey} / {PasswordKey} ayarı verilmemiş; panele giriş yapılamaz.",
                AdminEmailKey,
                AdminPasswordKey);
            return;
        }

        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser { UserName = email, Email = email, MustChangePassword = true };
            var created = await users.CreateAsync(user, password);
            if (!created.Succeeded)
            {
                logger.LogError(
                    "İlk Yönetici oluşturulamadı: {Errors}",
                    string.Join(", ", created.Errors.Select(error => error.Code)));
                return;
            }
        }

        await users.AddToRoleAsync(user, Roles.Administrator);
        logger.LogInformation("İlk kurulum: Yönetici hesabı {Email} açıldı; ilk girişte parola değişecek.", email);
    }
}
