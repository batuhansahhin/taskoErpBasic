using Tasko.Domain.Entities;

namespace Tasko.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    DbSet<Company> Companies { get; }

    DbSet<Warehouse> Warehouses { get; }

    DbSet<CashAccount> CashAccounts { get; }

    DbSet<StockCategory> StockCategories { get; }

    DbSet<StockCard> StockCards { get; }

    DbSet<ProductImage> ProductImages { get; }

    DbSet<StockCardBarcode> StockCardBarcodes { get; }

    DbSet<ProductChannelPrice> ProductChannelPrices { get; }

    DbSet<Customer> Customers { get; }

    DbSet<CustomerLedgerEntry> CustomerLedgerEntries { get; }

    DbSet<Supplier> Suppliers { get; }

    DbSet<SupplierLedgerEntry> SupplierLedgerEntries { get; }

    DbSet<EArchiveCredential> EArchiveCredentials { get; }



    DbSet<NumberSequence> NumberSequences { get; }

    DbSet<NumberSeries> NumberSeries { get; }

    DbSet<StockDocument> StockDocuments { get; }

    DbSet<StockDocumentLine> StockDocumentLines { get; }

    DbSet<StockLedgerEntry> StockLedgerEntries { get; }

    DbSet<StockBalance> StockBalances { get; }

    DbSet<ProductBundleItem> ProductBundleItems { get; }

    DbSet<MarketplaceStockSync> MarketplaceStockSyncs { get; }

    DbSet<MarketplaceProductMapping> MarketplaceProductMappings { get; }

    DbSet<MarketplaceOrder> MarketplaceOrders { get; }

    DbSet<StorefrontCustomer> StorefrontCustomers { get; }

    DbSet<StorefrontCustomerAddress> StorefrontCustomerAddresses { get; }

    DbSet<StorefrontFavorite> StorefrontFavorites { get; }

    DbSet<B2CCoupon> B2CCoupons { get; }

    DbSet<Carrier> Carriers { get; }

    DbSet<B2CProductListing> B2CProductListings { get; }

    DbSet<B2CCategorySetting> B2CCategorySettings { get; }

    DbSet<B2CIntegrationConfig> B2CIntegrationConfigs { get; }

    DbSet<B2CIntegrationLog> B2CIntegrationLogs { get; }

    DbSet<Campaign> Campaigns { get; }

    DbSet<CampaignTarget> CampaignTargets { get; }

    DbSet<MarketplaceOrderLine> MarketplaceOrderLines { get; }

    DbSet<MarketplaceCredential> MarketplaceCredentials { get; }

    DbSet<IntegrationLog> IntegrationLogs { get; }

    DbSet<BankAccount> BankAccounts { get; }

    DbSet<Bank> Banks { get; }

    DbSet<CardCategory> CardCategories { get; }

    DbSet<BankTransaction> BankTransactions { get; }

    DbSet<FinanceDocument> FinanceDocuments { get; }

    DbSet<FinanceDocumentLine> FinanceDocumentLines { get; }

    DbSet<ExpenseCard> ExpenseCards { get; }

    DbSet<SystemLog> SystemLogs { get; }

    DbSet<AuditLog> AuditLogs { get; }

    DbSet<StaffProfile> StaffProfiles { get; }

    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
