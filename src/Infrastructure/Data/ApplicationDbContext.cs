using System.Reflection;
using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Entities;
using Tasko.Infrastructure.Identity;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.EntityFrameworkCore;

namespace Tasko.Infrastructure.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>, IApplicationDbContext, IDataProtectionKeyContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    /// <summary>DataProtection anahtar halkası; şifreli sırlar ve portal oturumları sunucu yeniden başlasa da çözülebilir.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    public DbSet<Company> Companies => Set<Company>();

    public DbSet<Warehouse> Warehouses => Set<Warehouse>();

    public DbSet<CashAccount> CashAccounts => Set<CashAccount>();

    public DbSet<StockCategory> StockCategories => Set<StockCategory>();

    public DbSet<StockCard> StockCards => Set<StockCard>();

    public DbSet<ProductImage> ProductImages => Set<ProductImage>();

    public DbSet<StockCardBarcode> StockCardBarcodes => Set<StockCardBarcode>();


    public DbSet<ProductChannelPrice> ProductChannelPrices => Set<ProductChannelPrice>();

    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<CustomerLedgerEntry> CustomerLedgerEntries => Set<CustomerLedgerEntry>();

    public DbSet<Supplier> Suppliers => Set<Supplier>();

    public DbSet<SupplierLedgerEntry> SupplierLedgerEntries => Set<SupplierLedgerEntry>();

    public DbSet<EArchiveCredential> EArchiveCredentials => Set<EArchiveCredential>();



    public DbSet<NumberSequence> NumberSequences => Set<NumberSequence>();

    public DbSet<NumberSeries> NumberSeries => Set<NumberSeries>();

    public DbSet<StockDocument> StockDocuments => Set<StockDocument>();

    public DbSet<StockDocumentLine> StockDocumentLines => Set<StockDocumentLine>();

    public DbSet<StockLedgerEntry> StockLedgerEntries => Set<StockLedgerEntry>();

    public DbSet<StockBalance> StockBalances => Set<StockBalance>();

    public DbSet<ProductBundleItem> ProductBundleItems => Set<ProductBundleItem>();

    public DbSet<MarketplaceStockSync> MarketplaceStockSyncs => Set<MarketplaceStockSync>();

    public DbSet<MarketplaceProductMapping> MarketplaceProductMappings => Set<MarketplaceProductMapping>();

    public DbSet<MarketplaceOrder> MarketplaceOrders => Set<MarketplaceOrder>();

    public DbSet<StorefrontCustomer> StorefrontCustomers => Set<StorefrontCustomer>();

    public DbSet<StorefrontCustomerAddress> StorefrontCustomerAddresses => Set<StorefrontCustomerAddress>();

    public DbSet<StorefrontFavorite> StorefrontFavorites => Set<StorefrontFavorite>();

    public DbSet<B2CCoupon> B2CCoupons => Set<B2CCoupon>();

    public DbSet<Carrier> Carriers => Set<Carrier>();

    public DbSet<B2CProductListing> B2CProductListings => Set<B2CProductListing>();

    public DbSet<B2CCategorySetting> B2CCategorySettings => Set<B2CCategorySetting>();

    public DbSet<B2CIntegrationConfig> B2CIntegrationConfigs => Set<B2CIntegrationConfig>();

    public DbSet<B2CIntegrationLog> B2CIntegrationLogs => Set<B2CIntegrationLog>();

    public DbSet<Campaign> Campaigns => Set<Campaign>();

    public DbSet<CampaignTarget> CampaignTargets => Set<CampaignTarget>();

    public DbSet<MarketplaceOrderLine> MarketplaceOrderLines => Set<MarketplaceOrderLine>();

    public DbSet<MarketplaceCredential> MarketplaceCredentials => Set<MarketplaceCredential>();

    public DbSet<IntegrationLog> IntegrationLogs => Set<IntegrationLog>();

    public DbSet<BankAccount> BankAccounts => Set<BankAccount>();
    public DbSet<Bank> Banks => Set<Bank>();
    public DbSet<CardCategory> CardCategories => Set<CardCategory>();

    public DbSet<BankTransaction> BankTransactions => Set<BankTransaction>();

    public DbSet<FinanceDocument> FinanceDocuments => Set<FinanceDocument>();

    public DbSet<FinanceDocumentLine> FinanceDocumentLines => Set<FinanceDocumentLine>();

    public DbSet<ExpenseCard> ExpenseCards => Set<ExpenseCard>();

    public DbSet<SystemLog> SystemLogs => Set<SystemLog>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<StaffProfile> StaffProfiles => Set<StaffProfile>();



    /// <summary>
    /// Transaction, sağlayıcının yürütme stratejisi içinde açılır: SQL Server'da yeniden deneme (Aspire varsayılanı)
    /// kullanıcı transaction'ını ancak strateji üzerinden kabul eder. Geçici hatada tüm iş birimi yeniden çalışır.
    /// </summary>
    public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken)
    {
        // İç içe çağrı (ör. ödeme onayı içinden sipariş iptali) dıştaki transaction'a katılır.
        if (Database.CurrentTransaction is not null)
        {
            return action(cancellationToken);
        }

        var strategy = Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await Database.BeginTransactionAsync(token);
            await action(token);
            await transaction.CommitAsync(token);
        }, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());

        // SQLite DateTimeOffset karşılaştırmasını çeviremez: log tarihleri yalnız SQLite'ta tick olarak saklanır
        // (tarih filtresi ve saklama süresi temizliği). SQL Server şeması ve migration'lar değişmez.
        if (Database.IsSqlite())
        {
            var ticks = new DateTimeOffsetToBinaryConverter();
            builder.Entity<SystemLog>().Property(log => log.CreatedAt).HasConversion(ticks);
            builder.Entity<AuditLog>().Property(log => log.CreatedAt).HasConversion(ticks);
        }
    }
}
