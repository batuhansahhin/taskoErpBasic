using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Constants;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Inventory;
using Tasko.Infrastructure.Identity;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Tasko.Infrastructure.Data;

public static class InitialiserExtensions
{
    public static async Task InitialiseDatabaseAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();

        var initialiser = scope.ServiceProvider.GetRequiredService<ApplicationDbContextInitialiser>();

        await initialiser.InitialiseAsync();
        await initialiser.SeedAsync();
    }
}

public class ApplicationDbContextInitialiser
{
    private readonly ILogger<ApplicationDbContextInitialiser> _logger;
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly ISecretProtector _secrets;
    private readonly IConfiguration _configuration;

    public ApplicationDbContextInitialiser(
        ILogger<ApplicationDbContextInitialiser> logger,
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        ISecretProtector secrets,
        IConfiguration configuration)
    {
        _configuration = configuration;
        _secrets = secrets;
        _logger = logger;
        _context = context;
        _userManager = userManager;
        _roleManager = roleManager;
    }

    public async Task InitialiseAsync()
    {
        try
        {
            // See https://jasontaylor.dev/ef-core-database-initialisation-strategies
            if (_context.Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true)
            {
                await _context.Database.EnsureDeletedAsync();
                await _context.Database.EnsureCreatedAsync();
            }
            else
            {
                await _context.Database.MigrateAsync();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An error occurred while initialising the database.");
            throw;
        }
    }

    public async Task SeedAsync()
    {
        try
        {
            await TrySeedAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An error occurred while seeding the database.");
            throw;
        }
    }

    /// <summary>Sprint 1.9: düz metin kalmış entegrasyon sırlarını bir kez şifreler (idempotent).</summary>
    public async Task ProtectLegacySecretsAsync()
    {
        var prefix = ISecretProtector.Prefix;
        var marketplace = await _context.MarketplaceCredentials
            .Where(item => (item.ApiKey != "" && !item.ApiKey.StartsWith(prefix))
                || (item.ApiSecret != "" && !item.ApiSecret.StartsWith(prefix)))
            .ToListAsync();
        foreach (var item in marketplace)
        {
            item.ApiKey = _secrets.Protect(item.ApiKey);
            item.ApiSecret = _secrets.Protect(item.ApiSecret);
        }

        var eArchive = await _context.EArchiveCredentials
            .Where(item => (item.ApiKey != "" && !item.ApiKey.StartsWith(prefix))
                || (item.ApiSecret != "" && !item.ApiSecret.StartsWith(prefix)))
            .ToListAsync();
        foreach (var item in eArchive)
        {
            item.ApiKey = _secrets.Protect(item.ApiKey);
            item.ApiSecret = _secrets.Protect(item.ApiSecret);
        }

        if (marketplace.Count + eArchive.Count > 0)
        {
            await _context.SaveChangesAsync();
            _logger.LogInformation("Encrypted {Count} legacy integration credential rows.", marketplace.Count + eArchive.Count);
        }
    }

    public async Task TrySeedAsync()
    {
        await ProtectLegacySecretsAsync();

        await ProductionBootstrap.EnsureRolesAsync(_roleManager);

        // Emekli edilen eski "Cashier" rolünü mevcut veritabanlarında güvenle temizle.
        var retiredCashierRole = await _roleManager.FindByNameAsync("Cashier");
        if (retiredCashierRole is not null)
        {
            var cashierUsers = await _userManager.GetUsersInRoleAsync("Cashier");
            foreach (var cashierUser in cashierUsers)
            {
                await _userManager.RemoveFromRoleAsync(cashierUser, "Cashier");
            }

            await _roleManager.DeleteAsync(retiredCashierRole);
        }

        await EnsureDevelopmentAdministratorAsync();

        if (!_context.Companies.Any())
        {
            var company = new Company { Code = "001", Name = "Varsayılan Firma" };
            _context.Companies.Add(company);
            await _context.SaveChangesAsync();

            var warehouse = new Warehouse
            {
                CompanyId = company.Id,
                Code = "MRK",
                Name = "Merkez Depo"
            };
            _context.Warehouses.Add(warehouse);

            var uncategorized = new StockCategory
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
            };
            var rawMaterials = new StockCategory
            {
                CompanyId = company.Id,
                Code = "150",
                Name = "Hammaddeler",
                CardType = StockCardType.RawMaterial,
                UnitCode = "KG",
                CanPurchase = true,
                CanSell = false,
                PurchaseVatRate = 20m,
                SalesVatRate = 20m,
                DefaultVatRate = 20m
            };
            _context.StockCategories.AddRange(uncategorized, rawMaterials);
            await _context.SaveChangesAsync();

            var chemicals = new StockCategory
            {
                CompanyId = company.Id,
                ParentId = rawMaterials.Id,
                Code = "150.01",
                Name = "Kimyasal Hammaddeler",
                CardType = StockCardType.RawMaterial,
                UnitCode = "KG",
                CanPurchase = true,
                CanSell = false,
                PurchaseVatRate = 20m,
                SalesVatRate = 20m,
                DefaultVatRate = 20m
            };
            _context.StockCategories.Add(chemicals);
            await _context.SaveChangesAsync();

            var demoMaterial = new StockCard
            {
                CompanyId = company.Id,
                CategoryId = uncategorized.Id,
                Code = "000-0001",
                Name = "Demo Malzeme",
                Barcode = "8690000000001",
                CardType = StockCardType.Commercial,
                UnitCode = "AD",
                CanPurchase = true,
                CanSell = true,
                PurchaseVatRate = 20m,
                SalesVatRate = 20m,
                IsActive = true
            };
            _context.StockCards.AddRange(
                demoMaterial,
                new StockCard
                {
                    CompanyId = company.Id,
                    CategoryId = chemicals.Id,
                    Code = "150.01-0001",
                    Name = "Demo Hammadde",
                    CardType = StockCardType.RawMaterial,
                    UnitCode = "KG",
                    CanPurchase = true,
                    CanSell = false,
                    PurchaseVatRate = 20m,
                    SalesVatRate = 20m,
                    IsActive = true
                });

            _context.NumberSequences.AddRange(
                new NumberSequence { CompanyId = company.Id, DocumentType = "StockCard:000", LastNumber = 1 },
                new NumberSequence { CompanyId = company.Id, DocumentType = "StockCard:150.01", LastNumber = 1 },
                new NumberSequence { CompanyId = company.Id, DocumentType = "StockCard:KUP", LastNumber = 1 },
                new NumberSequence { CompanyId = company.Id, DocumentType = "StockCard:PEL", LastNumber = 3 },
                new NumberSequence { CompanyId = company.Id, DocumentType = "StockCard:SET", LastNumber = 4 },
                new NumberSequence { CompanyId = company.Id, DocumentType = "Customer", LastNumber = 1 },
                new NumberSequence { CompanyId = company.Id, DocumentType = "Supplier", LastNumber = 1 });

            _context.Customers.Add(new Customer
            {
                CompanyId = company.Id,
                Code = "0000000001",
                Name = "Demo Müşteri"
            });
            _context.Suppliers.Add(new Supplier
            {
                CompanyId = company.Id,
                Code = "0000000001",
                Name = "Demo Tedarikçi"
            });

            demoMaterial.StorePrice = 80m;

            await SeedGiftShop(company, warehouse);

            await _context.SaveChangesAsync();
            await Tasko.Application.Sales.Storefront.B2CIsolatedStore.EnsureSeededAsync(_context, company.Id, CancellationToken.None);
        }
        else
        {
            var companyId = await _context.Companies.Select(item => item.Id).FirstOrDefaultAsync();
            if (companyId > 0)
            {
                await Tasko.Application.Sales.Storefront.B2CIsolatedStore.EnsureSeededAsync(_context, companyId, CancellationToken.None);
            }
        }
    }

    private const string DefaultAdminEmail = "administrator@localhost";
    private const string DefaultAdminPassword = "Administrator1!";

    /// <summary>
    /// Geliştirme yöneticisi. E-posta ve parola User Secrets'tan (<c>Seed:AdminEmail</c>, <c>Seed:AdminPassword</c>)
    /// okunur; repoda gerçek hesap tutulmaz. Ayar yoksa (testler) bilinen varsayılan kullanılır ve ilk girişte değişir.
    /// Ayarlı e-posta ilk kez verildiğinde eski varsayılan hesap bu e-postaya taşınır (rol ve kayıtlar korunur).
    /// </summary>
    private async Task EnsureDevelopmentAdministratorAsync()
    {
        var configuredEmail = _configuration["Seed:AdminEmail"]?.Trim();
        var configuredPassword = _configuration["Seed:AdminPassword"];
        var useConfigured = !string.IsNullOrEmpty(configuredEmail) && !string.IsNullOrEmpty(configuredPassword);
        var email = useConfigured ? configuredEmail! : DefaultAdminEmail;

        var administrator = await _userManager.FindByNameAsync(email);
        if (administrator is null && useConfigured)
        {
            var legacy = await _userManager.FindByNameAsync(DefaultAdminEmail);
            if (legacy is not null)
            {
                legacy.UserName = email;
                legacy.Email = email;
                legacy.EmailConfirmed = true;
                legacy.MustChangePassword = false;
                await RequireSucceededAsync(_userManager.UpdateAsync(legacy), "Yönetici e-postası taşınamadı");
                var token = await _userManager.GeneratePasswordResetTokenAsync(legacy);
                await RequireSucceededAsync(_userManager.ResetPasswordAsync(legacy, token, configuredPassword!), "Yönetici parolası ayarlanamadı");
                _logger.LogInformation("Geliştirme yöneticisi {Email} adresine taşındı.", email);
                administrator = legacy;
            }
        }

        if (administrator is null)
        {
            administrator = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = useConfigured,
                // Bilinen varsayılan parola ilk girişte değişir (Seed:RequireAdminPasswordChange=false yalnız testlerde).
                MustChangePassword = !useConfigured && _configuration.GetValue("Seed:RequireAdminPasswordChange", true)
            };
            await RequireSucceededAsync(
                _userManager.CreateAsync(administrator, useConfigured ? configuredPassword! : DefaultAdminPassword),
                "Yönetici oluşturulamadı");
        }

        if (!await _userManager.IsInRoleAsync(administrator, Roles.Administrator))
        {
            await _userManager.AddToRoleAsync(administrator, Roles.Administrator);
        }
    }

    private static async Task RequireSucceededAsync(Task<IdentityResult> operation, string message)
    {
        var result = await operation;
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"{message}: {string.Join(", ", result.Errors.Select(error => error.Code))}");
        }
    }

    private async Task SeedGiftShop(Company company, Warehouse warehouse)
    {
        var cups = Category(company, "KUP", "Kupalar", 2.5m, 15m);
        var plush = Category(company, "PEL", "Peluş Oyuncaklar", 8m, 18m);
        var gifts = Category(company, "SET", "Hediye Setleri", 5m, 12m);
        _context.StockCategories.AddRange(cups, plush, gifts);

        var cup = Card(company, cups, "KUP-0001", "Seramik Kupa", "8690000001101");
        var bear = Card(company, plush, "PEL-0001", "Ayıcık", null);
        var creamBear = Card(company, plush, "PEL-0002", "Ayıcık Krem", "8690000001201", bear, "Krem", "25 cm");
        var brownBear = Card(company, plush, "PEL-0003", "Ayıcık Kahve", "8690000001202", bear, "Kahve", "40 cm");
        var redPen = Card(company, gifts, "SET-0001", "Kırmızı Kalem", "8690000001301");
        var whitePen = Card(company, gifts, "SET-0002", "Beyaz Kalem", "8690000001302");
        var kraftPen = Card(company, gifts, "SET-0003", "Kraft Kalem", "8690000001303");
        var valentine = Card(company, gifts, "SET-0004", "Sevgililer Günü Seti", "8690000001401");
        valentine.IsBundle = true;
        _context.StockCards.AddRange(cup, bear, creamBear, brownBear, redPen, whitePen, kraftPen, valentine);
        _context.ProductBundleItems.AddRange(
            Recipe(company, valentine, redPen),
            Recipe(company, valentine, whitePen),
            Recipe(company, valentine, kraftPen));
        await _context.SaveChangesAsync();

        await OpeningStockAsync(company, warehouse,
            (cup, 24, 35m),
            (creamBear, 12, 80m),
            (brownBear, 8, 120m),
            (redPen, 40, 6m),
            (whitePen, 40, 6m),
            (kraftPen, 40, 8m));

        Prices(company, cups, cup, 149.90m, 159.90m);
        Prices(company, plush, creamBear, 249.90m, 269.90m);
        Prices(company, plush, brownBear, 349.90m, 369.90m);
        Prices(company, gifts, redPen, 29.90m, 34.90m);
        Prices(company, gifts, whitePen, 29.90m, 34.90m);
        Prices(company, gifts, kraftPen, 29.90m, 34.90m);
        Prices(company, gifts, valentine, 99.90m, 109.90m);

        PublishOnB2C(company, cup, "seramik-kupa", 10, featured: true, b2cPrice: 129.90m);
        PublishOnB2C(company, creamBear, "ayicik-krem", 20, b2cPrice: 229.90m);
        PublishOnB2C(company, brownBear, "ayicik-kahve", 30);
        PublishOnB2C(company, redPen, "kirmizi-kalem", 40);
        PublishOnB2C(company, whitePen, "beyaz-kalem", 50);
        PublishOnB2C(company, kraftPen, "kraft-kalem", 60);
        PublishOnB2C(company, valentine, "sevgililer-gunu-seti", 15, featured: true, b2cPrice: 89.90m);
    }

    private void PublishOnB2C(Company company, StockCard card, string slug, int displayOrder, bool featured = false, decimal? b2cPrice = null)
    {
        card.Slug = slug;
        card.IsPublishedOnB2C = true;
        card.IsFeaturedOnB2C = featured;
        card.B2CDisplayOrder = displayOrder;
        card.WebDescription ??= $"{card.Name} vitrin açıklaması";
        if (b2cPrice is not decimal price)
        {
            return;
        }

        card.WebPrice = price;
    }

    private static StockCategory Category(Company company, string code, string name, decimal packaging, decimal commission)
    {
        return new StockCategory
        {
            CompanyId = company.Id,
            Code = code,
            Name = name,
            CardType = StockCardType.Commercial,
            UnitCode = "AD",
            CanPurchase = true,
            CanSell = true,
            PurchaseVatRate = 20m,
            SalesVatRate = 20m,
            DefaultVatRate = 20m,
            DefaultPackagingCost = packaging,
            DefaultCommissionRate = commission
        };
    }

    private static StockCard Card(
        Company company,
        StockCategory category,
        string code,
        string name,
        string? barcode,
        StockCard? parent = null,
        string? color = null,
        string? size = null)
    {
        return new StockCard
        {
            CompanyId = company.Id,
            Category = category,
            Code = code,
            Name = name,
            Barcode = barcode,
            Parent = parent,
            Color = color,
            Size = size,
            CardType = StockCardType.Commercial,
            UnitCode = "AD",
            CanPurchase = true,
            CanSell = true,
            PurchaseVatRate = 20m,
            SalesVatRate = 20m,
            IsActive = true
        };
    }

    private static ProductBundleItem Recipe(Company company, StockCard bundle, StockCard component)
    {
        return new ProductBundleItem
        {
            CompanyId = company.Id,
            Bundle = bundle,
            Component = component,
            Quantity = 1m
        };
    }

    /// <summary>
    /// Demo açılış stoğu işlenmiş devir fişiyle yazılır: depo bakiyesi stok hareketlerinin toplamına eşit kalır
    /// (Sprint 10.3 göç doğrulaması bu eşitliği denetler).
    /// </summary>
    private async Task OpeningStockAsync(Company company, Warehouse warehouse, params (StockCard Card, decimal Quantity, decimal UnitCost)[] lines)
    {
        var postedAt = DateTimeOffset.UtcNow;
        var document = StockDocument.CreateDraft(
            company.Id, StockDocumentType.OpeningEntry, "DEMO-DEVIR", DateOnly.FromDateTime(postedAt.UtcDateTime), warehouse.Id, "Demo açılış stoğu");
        foreach (var line in lines)
        {
            document.AddLine(line.Card.Id, line.Quantity, line.UnitCost);
        }

        _context.StockDocuments.Add(document);
        await _context.SaveChangesAsync();

        var posting = document.Post(DocumentPostingRules.For(StockDocumentType.OpeningEntry), postedAt);
        _context.StockLedgerEntries.AddRange(posting.StockEntries);
        foreach (var line in lines)
        {
            _context.StockBalances.Add(new StockBalance
            {
                CompanyId = company.Id,
                WarehouseId = warehouse.Id,
                StockCardId = line.Card.Id,
                Quantity = line.Quantity,
                AverageUnitCost = line.UnitCost
            });
        }
    }

    private void Prices(Company company, StockCategory category, StockCard card, decimal storePrice, decimal marketPrice)
    {
        card.StorePrice = storePrice;
        foreach (var channel in new[] { SalesChannel.Store, SalesChannel.Trendyol, SalesChannel.Hepsiburada, SalesChannel.Ciceksepeti })
        {
            var market = channel != SalesChannel.Store;
            _context.ProductChannelPrices.Add(new ProductChannelPrice
            {
                CompanyId = company.Id,
                StockCard = card,
                Channel = channel,
                SalePrice = market ? marketPrice : 0m,
                VatRate = category.DefaultVatRate,
                CommissionRate = market ? category.DefaultCommissionRate : 0m,
                PackagingCost = category.DefaultPackagingCost,
                WithholdingTaxRate = market ? 1m : 0m,
                IsActive = true
            });
        }
    }
}
