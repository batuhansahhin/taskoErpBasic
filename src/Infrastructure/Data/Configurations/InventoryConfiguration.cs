using Tasko.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Tasko.Infrastructure.Data.Configurations;

public class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
    public void Configure(EntityTypeBuilder<Company> builder)
    {
        builder.Property(c => c.Code).HasMaxLength(32).IsRequired();
        builder.Property(c => c.Name).HasMaxLength(200).IsRequired();
        builder.Property(c => c.TaxNumber).HasMaxLength(11);
        builder.Property(c => c.B2CShippingFee).HasPrecision(18, 4);
        builder.Property(c => c.B2CFreeShippingThreshold).HasPrecision(18, 4);
        builder.Property(c => c.B2CBankAccountInfo).HasMaxLength(300);
        builder.Property(c => c.HideUncategorizedProducts).HasDefaultValue(true);
        builder.Property(c => c.HideOutOfStockProducts).HasDefaultValue(true);
        builder.Property(c => c.SafetyStockBuffer).HasDefaultValue(0);
        builder.Property(c => c.StorefrontTitle).HasMaxLength(120);
        builder.Property(c => c.AnnouncementText).HasMaxLength(240);
        builder.Property(c => c.HeroBannerText).HasMaxLength(300);
        builder.Property(c => c.LogoUrl).HasMaxLength(500);
        builder.Property(c => c.PrimaryColor).HasMaxLength(7);
        builder.Property(c => c.ContactAddress).HasMaxLength(400);
        builder.Property(c => c.ContactPhone).HasMaxLength(40);
        builder.Property(c => c.ContactEmail).HasMaxLength(120);
        builder.Property(c => c.TaxOffice).HasMaxLength(120);
        builder.Property(c => c.AboutText).HasMaxLength(4000);
        builder.Property(c => c.DeliveryReturnsText).HasMaxLength(4000);
        builder.Property(c => c.DistanceSalesText).HasMaxLength(4000);
        builder.Property(c => c.KvkkText).HasMaxLength(4000);
        builder.HasIndex(c => c.Code).IsUnique();
    }
}

public class WarehouseConfiguration : IEntityTypeConfiguration<Warehouse>
{
    public void Configure(EntityTypeBuilder<Warehouse> builder)
    {
        builder.Property(w => w.Code).HasMaxLength(32).IsRequired();
        builder.Property(w => w.Name).HasMaxLength(200).IsRequired();
        builder.HasIndex(w => new { w.CompanyId, w.Code }).IsUnique();
        builder.HasOne(w => w.Company).WithMany().HasForeignKey(w => w.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class StockCategoryConfiguration : IEntityTypeConfiguration<StockCategory>
{
    public void Configure(EntityTypeBuilder<StockCategory> builder)
    {
        builder.ToTable("ProductCategory");
        builder.Property(c => c.Code).HasMaxLength(32).IsRequired();
        builder.Property(c => c.Name).HasMaxLength(200).IsRequired();
        builder.Property(c => c.UnitCode).HasMaxLength(8).IsRequired();
        builder.Property(c => c.PurchaseVatRate).HasPrecision(5, 2);
        builder.Property(c => c.SalesVatRate).HasPrecision(5, 2);
        builder.Property(c => c.DefaultVatRate).HasPrecision(5, 2);
        builder.Property(c => c.DefaultPackagingCost).HasPrecision(18, 4);
        builder.Property(c => c.DefaultCommissionRate).HasPrecision(18, 4);
        builder.Property(c => c.CollectionBadge).HasMaxLength(40);
        builder.HasIndex(c => new { c.CompanyId, c.Code }).IsUnique();
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.Parent).WithMany().HasForeignKey(c => c.ParentId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class StockCardConfiguration : IEntityTypeConfiguration<StockCard>
{
    public void Configure(EntityTypeBuilder<StockCard> builder)
    {
        builder.ToTable("Product");
        builder.Property(c => c.Code).HasMaxLength(64).IsRequired();
        builder.Property(c => c.Name).HasMaxLength(200).IsRequired();
        builder.Property(c => c.Barcode).HasMaxLength(32);
        builder.Property(c => c.Color).HasMaxLength(32);
        builder.Property(c => c.Size).HasMaxLength(32);
        builder.Property(c => c.UnitCode).HasMaxLength(8).IsRequired();
        builder.Property(c => c.PurchaseVatRate).HasPrecision(5, 2);
        builder.Property(c => c.SalesVatRate).HasPrecision(5, 2);
        builder.Property(c => c.CriticalStockLevel).HasPrecision(18, 4);
        builder.Property(c => c.MaxStockLevel).HasPrecision(18, 4);
        builder.Property(c => c.Description).HasMaxLength(500);
        builder.Property(c => c.PurchaseUnitPrice).HasPrecision(18, 4);
        builder.Property(c => c.PurchaseDiscountRate).HasPrecision(5, 2);
        builder.Property(c => c.SalesDiscountRate).HasPrecision(5, 2);
        builder.Property(c => c.SupplierProductCode).HasMaxLength(64);
        builder.Property(c => c.Slug).HasMaxLength(150);
        builder.Property(c => c.WebDescription);
        builder.Property(c => c.B2BWholesalePrice).HasPrecision(18, 4);
        builder.Property(c => c.B2BMinOrderQuantity).HasDefaultValue(1);
        builder.Property(c => c.B2CDisplayOrder).HasDefaultValue(100);
        builder.HasIndex(c => c.Slug).IsUnique();
        builder.HasIndex(c => new { c.CompanyId, c.Code }).IsUnique();
        builder.HasIndex(c => c.ParentProductId);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.Category).WithMany().HasForeignKey(c => c.CategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.Parent).WithMany().HasForeignKey(c => c.ParentProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.PreferredSupplier).WithMany().HasForeignKey(c => c.PreferredSupplierId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ProductImageConfiguration : IEntityTypeConfiguration<ProductImage>
{
    public void Configure(EntityTypeBuilder<ProductImage> builder)
    {
        builder.ToTable("ProductImage");
        builder.Property(image => image.ProductId).HasColumnName("ProductId");
        builder.Property(image => image.ImageUrl).HasMaxLength(500).IsRequired();
        builder.HasIndex(image => new { image.ProductId, image.DisplayOrder });
        builder.HasOne(image => image.Product).WithMany().HasForeignKey(image => image.ProductId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class StockCardBarcodeConfiguration : IEntityTypeConfiguration<StockCardBarcode>
{
    public void Configure(EntityTypeBuilder<StockCardBarcode> builder)
    {
        builder.Property(b => b.Barcode).HasMaxLength(32).IsRequired();
        builder.HasIndex(b => new { b.CompanyId, b.Barcode }).IsUnique();
        builder.HasOne(b => b.StockCard).WithMany().HasForeignKey(b => b.StockCardId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class StockCardPriceConfiguration : IEntityTypeConfiguration<StockCardPrice>
{
    public void Configure(EntityTypeBuilder<StockCardPrice> builder)
    {
        builder.Property(p => p.CurrencyCode).HasMaxLength(8).IsRequired();
        builder.Property(p => p.Amount).HasPrecision(18, 4);
        builder.HasIndex(p => new { p.StockCardId, p.Kind, p.ValidFrom });
        builder.HasOne(p => p.StockCard).WithMany().HasForeignKey(p => p.StockCardId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(p => p.Supplier).WithMany().HasForeignKey(p => p.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Customer).WithMany().HasForeignKey(p => p.CustomerId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.Property(c => c.Code).HasMaxLength(16).IsRequired();
        builder.Property(c => c.Name).HasMaxLength(200).IsRequired();
        builder.Property(c => c.Phone).HasMaxLength(32);
        builder.Property(c => c.InvoiceCity).HasMaxLength(80);
        builder.Property(c => c.InvoiceDistrict).HasMaxLength(80);
        builder.Property(c => c.InvoiceAddress).HasMaxLength(500);
        builder.Property(c => c.Note).HasMaxLength(500);
        builder.Property(c => c.CreditLimit).HasPrecision(18, 4);
        builder.Property(c => c.DealerLoginCode).HasMaxLength(50);
        builder.Property(c => c.DealerPasswordHash).HasMaxLength(200);
        builder.HasIndex(c => new { c.CompanyId, c.Code }).IsUnique();
        builder.HasIndex(c => c.DealerLoginCode).IsUnique();
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CustomerLedgerEntryConfiguration : IEntityTypeConfiguration<CustomerLedgerEntry>
{
    public void Configure(EntityTypeBuilder<CustomerLedgerEntry> builder)
    {
        builder.Property(e => e.Amount).HasPrecision(18, 4);
        builder.Property(e => e.Note).HasMaxLength(500);
        builder.Property(e => e.DocumentNo).HasMaxLength(32);
        builder.HasIndex(e => new { e.CompanyId, e.CustomerId, e.TransactionDate });
        builder.HasOne(e => e.Company).WithMany().HasForeignKey(e => e.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.Customer).WithMany().HasForeignKey(e => e.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.StockDocument).WithMany().HasForeignKey(e => e.StockDocumentId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> builder)
    {
        builder.Property(s => s.Code).HasMaxLength(16).IsRequired();
        builder.Property(s => s.Name).HasMaxLength(200).IsRequired();
        builder.Property(s => s.InvoiceCity).HasMaxLength(80);
        builder.Property(s => s.InvoiceDistrict).HasMaxLength(80);
        builder.Property(s => s.InvoiceAddress).HasMaxLength(500);
        builder.HasIndex(s => new { s.CompanyId, s.Code }).IsUnique();
        builder.HasOne(s => s.Company).WithMany().HasForeignKey(s => s.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class SupplierLedgerEntryConfiguration : IEntityTypeConfiguration<SupplierLedgerEntry>
{
    public void Configure(EntityTypeBuilder<SupplierLedgerEntry> builder)
    {
        builder.Property(e => e.Amount).HasPrecision(18, 4);
        builder.Property(e => e.Note).HasMaxLength(500);
        builder.Property(e => e.DocumentNo).HasMaxLength(32);
        builder.HasIndex(e => new { e.CompanyId, e.SupplierId, e.TransactionDate });
        builder.HasOne(e => e.Company).WithMany().HasForeignKey(e => e.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.Supplier).WithMany().HasForeignKey(e => e.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.StockDocument).WithMany().HasForeignKey(e => e.StockDocumentId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class EArchiveCredentialConfiguration : IEntityTypeConfiguration<EArchiveCredential>
{
    public void Configure(EntityTypeBuilder<EArchiveCredential> builder)
    {
        builder.Property(c => c.BaseUrl).HasMaxLength(300);
        builder.Property(c => c.ApiKey).HasMaxLength(1000);
        builder.Property(c => c.ApiSecret).HasMaxLength(1000);
        builder.Property(c => c.CompanyOrSupplierId).HasMaxLength(80);
        builder.HasIndex(c => new { c.CompanyId, c.Provider }).IsUnique();
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class StockSupplyPlaceConfiguration : IEntityTypeConfiguration<StockSupplyPlace>
{
    public void Configure(EntityTypeBuilder<StockSupplyPlace> builder)
    {
        builder.Property(p => p.SupplierStockCode).HasMaxLength(64).IsRequired();
        builder.HasIndex(p => new { p.StockCardId, p.SupplierId }).IsUnique();
        builder.HasOne(p => p.StockCard).WithMany().HasForeignKey(p => p.StockCardId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(p => p.Supplier).WithMany().HasForeignKey(p => p.SupplierId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class StockSalesPlaceConfiguration : IEntityTypeConfiguration<StockSalesPlace>
{
    public void Configure(EntityTypeBuilder<StockSalesPlace> builder)
    {
        builder.Property(p => p.CustomerStockCode).HasMaxLength(64).IsRequired();
        builder.HasIndex(p => new { p.StockCardId, p.CustomerId }).IsUnique();
        builder.HasOne(p => p.StockCard).WithMany().HasForeignKey(p => p.StockCardId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(p => p.Customer).WithMany().HasForeignKey(p => p.CustomerId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class NumberSeriesConfiguration : IEntityTypeConfiguration<NumberSeries>
{
    public void Configure(EntityTypeBuilder<NumberSeries> builder)
    {
        builder.Property(s => s.Key).HasMaxLength(32).IsRequired();
        builder.Property(s => s.Title).HasMaxLength(80).IsRequired();
        builder.Property(s => s.Prefix).HasMaxLength(6).IsRequired();
        builder.HasIndex(s => new { s.CompanyId, s.Key }).IsUnique();
        builder.HasOne(s => s.Company).WithMany().HasForeignKey(s => s.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class NumberSequenceConfiguration : IEntityTypeConfiguration<NumberSequence>
{
    public void Configure(EntityTypeBuilder<NumberSequence> builder)
    {
        builder.Property(s => s.DocumentType).HasMaxLength(64).IsRequired();
        builder.HasIndex(s => new { s.CompanyId, s.DocumentType }).IsUnique();
    }
}

public class StockDocumentConfiguration : IEntityTypeConfiguration<StockDocument>
{
    public void Configure(EntityTypeBuilder<StockDocument> builder)
    {
        builder.Property(d => d.DocumentNo).HasMaxLength(32).IsRequired();
        builder.Property(d => d.Description).HasMaxLength(500);
        builder.Property(d => d.InvoiceNo).HasMaxLength(32);
        builder.HasIndex(d => new { d.CompanyId, d.DocumentType, d.DocumentNo }).IsUnique();
        builder.HasOne(d => d.Company).WithMany().HasForeignKey(d => d.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Customer>().WithMany().HasForeignKey(d => d.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Supplier>().WithMany().HasForeignKey(d => d.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(d => d.Warehouse).WithMany().HasForeignKey(d => d.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(d => d.TargetWarehouse).WithMany().HasForeignKey(d => d.TargetWarehouseId).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(d => d.TargetWarehouseId);
        builder.HasMany(d => d.Lines).WithOne(l => l.StockDocument).HasForeignKey(l => l.StockDocumentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(d => d.Payments).WithOne(p => p.StockDocument).HasForeignKey(p => p.StockDocumentId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class CashCloseConfiguration : IEntityTypeConfiguration<CashClose>
{
    public void Configure(EntityTypeBuilder<CashClose> builder)
    {
        builder.ToTable("CashClose");
        builder.Property(c => c.PosCash).HasPrecision(18, 4);
        builder.Property(c => c.CollectionCash).HasPrecision(18, 4);
        builder.Property(c => c.CardTotal).HasPrecision(18, 4);
        builder.Property(c => c.CountedCash).HasPrecision(18, 4);
        builder.Property(c => c.Difference).HasPrecision(18, 4);
        builder.HasIndex(c => new { c.CompanyId, c.BusinessDate }).IsUnique();
    }
}

public class StockDocumentLineConfiguration : IEntityTypeConfiguration<StockDocumentLine>
{
    public void Configure(EntityTypeBuilder<StockDocumentLine> builder)
    {
        builder.Property(l => l.Quantity).HasPrecision(18, 4);
        builder.Property(l => l.UnitCost).HasPrecision(18, 4);
        builder.Property(l => l.UnitPrice).HasPrecision(18, 4);
        builder.Property(l => l.ChannelDeductionSnapshot).HasPrecision(18, 4);
        builder.Property(l => l.NetProfitSnapshot).HasPrecision(18, 4);
        builder.HasOne(l => l.StockCard).WithMany().HasForeignKey(l => l.StockCardId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class StockLedgerEntryConfiguration : IEntityTypeConfiguration<StockLedgerEntry>
{
    public void Configure(EntityTypeBuilder<StockLedgerEntry> builder)
    {
        builder.Property(e => e.Quantity).HasPrecision(18, 4);
        builder.Property(e => e.UnitCost).HasPrecision(18, 4);
        builder.Property(e => e.UnitPrice).HasPrecision(18, 4);
        builder.Property(e => e.ChannelDeductionSnapshot).HasPrecision(18, 4);
        builder.Property(e => e.NetProfitSnapshot).HasPrecision(18, 4);
        builder.HasIndex(e => e.StockDocumentId);
        builder.HasIndex(e => new { e.StockCardId, e.WarehouseId });
        builder.HasOne<StockDocument>().WithMany().HasForeignKey(e => e.StockDocumentId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class StockBalanceConfiguration : IEntityTypeConfiguration<StockBalance>
{
    public void Configure(EntityTypeBuilder<StockBalance> builder)
    {
        builder.Property(b => b.Quantity).HasPrecision(18, 4);
        builder.Property(b => b.AverageUnitCost).HasPrecision(18, 4);
        builder.Property(b => b.RowVersion).IsConcurrencyToken();
        builder.HasIndex(b => new { b.CompanyId, b.WarehouseId, b.StockCardId }).IsUnique();
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(b => b.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockCard>().WithMany().HasForeignKey(b => b.StockCardId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ProductBundleItemConfiguration : IEntityTypeConfiguration<ProductBundleItem>
{
    public void Configure(EntityTypeBuilder<ProductBundleItem> builder)
    {
        builder.ToTable("ProductBundleItem");
        builder.Property(i => i.Quantity).HasPrecision(18, 4);
        builder.HasIndex(i => new { i.BundleStockCardId, i.ComponentStockCardId }).IsUnique();
        builder.HasOne(i => i.Bundle).WithMany().HasForeignKey(i => i.BundleStockCardId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.Component).WithMany().HasForeignKey(i => i.ComponentStockCardId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class StockDocumentPaymentConfiguration : IEntityTypeConfiguration<StockDocumentPayment>
{
    public void Configure(EntityTypeBuilder<StockDocumentPayment> builder)
    {
        builder.Property(p => p.Amount).HasPrecision(18, 4);
    }
}

public class ProductChannelPriceConfiguration : IEntityTypeConfiguration<ProductChannelPrice>
{
    public void Configure(EntityTypeBuilder<ProductChannelPrice> builder)
    {
        builder.ToTable("ProductChannelPrice");
        builder.Property(p => p.SalePrice).HasPrecision(18, 4);
        builder.Property(p => p.VatRate).HasPrecision(18, 4);
        builder.Property(p => p.CommissionRate).HasPrecision(18, 4);
        builder.Property(p => p.OutgoingShippingCost).HasPrecision(18, 4);
        builder.Property(p => p.ReturnShippingCost).HasPrecision(18, 4);
        builder.Property(p => p.ExtraLogisticsFee).HasPrecision(18, 4);
        builder.Property(p => p.PackagingCost).HasPrecision(18, 4);
        builder.Property(p => p.PlatformServiceFee).HasPrecision(18, 4);
        builder.Property(p => p.WithholdingTaxRate).HasPrecision(18, 4);
        builder.Property(p => p.AdCostRate).HasPrecision(18, 4);
        builder.Property(p => p.EstimatedReturnRate).HasPrecision(18, 4);
        builder.Property(p => p.DamageLossRate).HasPrecision(18, 4);
        builder.HasIndex(p => new { p.StockCardId, p.Channel }).IsUnique();
        builder.HasOne(p => p.StockCard).WithMany().HasForeignKey(p => p.StockCardId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class MarketplaceProductMappingConfiguration : IEntityTypeConfiguration<MarketplaceProductMapping>
{
    public void Configure(EntityTypeBuilder<MarketplaceProductMapping> builder)
    {
        builder.ToTable("MarketplaceProductMapping");
        builder.Property(m => m.StockCardId).HasColumnName("ProductId");
        builder.Property(m => m.ExternalSku).HasMaxLength(64);
        builder.Property(m => m.ExternalBarcode).HasMaxLength(64).IsRequired();
        builder.Property(m => m.LastSyncedQuantity).HasPrecision(18, 4);
        builder.HasIndex(m => new { m.Channel, m.ExternalBarcode }).IsUnique();
        builder.HasIndex(m => new { m.CompanyId, m.StockCardId, m.Channel }).IsUnique();
        builder.HasOne(m => m.StockCard).WithMany().HasForeignKey(m => m.StockCardId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class MarketplaceOrderConfiguration : IEntityTypeConfiguration<MarketplaceOrder>
{
    public void Configure(EntityTypeBuilder<MarketplaceOrder> builder)
    {
        builder.ToTable("MarketplaceOrder");
        builder.Property(o => o.OrderNumber).HasMaxLength(64).IsRequired();
        builder.Property(o => o.CustomerName).HasMaxLength(200).IsRequired();
        builder.Property(o => o.City).HasMaxLength(80);
        builder.Property(o => o.District).HasMaxLength(80);
        builder.Property(o => o.CargoTrackingCode).HasMaxLength(64);
        builder.Property(o => o.Phone).HasMaxLength(32);
        builder.Property(o => o.ShippingFee).HasPrecision(18, 4);
        builder.Property(o => o.PaymentMethod).HasMaxLength(32);
        builder.Property(o => o.PaymentToken).HasMaxLength(128);
        builder.Property(o => o.CouponCode).HasMaxLength(40);
        builder.Property(o => o.DiscountAmount).HasPrecision(18, 4);
        builder.Property(o => o.GiftNote).HasMaxLength(120);
        builder.Property(o => o.InvoiceType).HasMaxLength(20);
        builder.Property(o => o.TaxId).HasMaxLength(11);
        builder.Property(o => o.CompanyTitle).HasMaxLength(200);
        builder.Property(o => o.ReturnRequestNote).HasMaxLength(300);
        builder.HasIndex(o => new { o.CompanyId, o.Channel, o.OrderNumber }).IsUnique();
        builder.HasIndex(o => o.StorefrontCustomerId);
        builder.HasOne(o => o.StockDocument).WithMany().HasForeignKey(o => o.StockDocumentId).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(o => o.StorefrontCustomer).WithMany().HasForeignKey(o => o.StorefrontCustomerId).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(o => o.Lines).WithOne(l => l.MarketplaceOrder).HasForeignKey(l => l.MarketplaceOrderId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class StorefrontCustomerConfiguration : IEntityTypeConfiguration<StorefrontCustomer>
{
    public void Configure(EntityTypeBuilder<StorefrontCustomer> builder)
    {
        builder.ToTable("StorefrontCustomer");
        builder.Property(c => c.FullName).HasMaxLength(200).IsRequired();
        builder.Property(c => c.Email).HasMaxLength(200).IsRequired();
        builder.Property(c => c.Phone).HasMaxLength(32);
        builder.Property(c => c.PasswordHash).HasMaxLength(500).IsRequired();
        builder.Property(c => c.TaxId).HasMaxLength(20);
        builder.Property(c => c.TaxOffice).HasMaxLength(80);
        builder.Property(c => c.CompanyTitle).HasMaxLength(200);
        builder.HasIndex(c => new { c.CompanyId, c.Email }).IsUnique();
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(c => c.Addresses).WithOne(a => a.Customer).HasForeignKey(a => a.CustomerId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(c => c.Favorites).WithOne(f => f.Customer).HasForeignKey(f => f.CustomerId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class StorefrontCustomerAddressConfiguration : IEntityTypeConfiguration<StorefrontCustomerAddress>
{
    public void Configure(EntityTypeBuilder<StorefrontCustomerAddress> builder)
    {
        builder.ToTable("StorefrontCustomerAddress");
        builder.Property(a => a.Title).HasMaxLength(40).IsRequired();
        builder.Property(a => a.RecipientName).HasMaxLength(200).IsRequired();
        builder.Property(a => a.Phone).HasMaxLength(32);
        builder.Property(a => a.City).HasMaxLength(80).IsRequired();
        builder.Property(a => a.District).HasMaxLength(80);
        builder.Property(a => a.FullAddress).HasMaxLength(400).IsRequired();
        builder.HasIndex(a => a.CustomerId);
    }
}

public class StorefrontFavoriteConfiguration : IEntityTypeConfiguration<StorefrontFavorite>
{
    public void Configure(EntityTypeBuilder<StorefrontFavorite> builder)
    {
        builder.ToTable("StorefrontFavorite");
        builder.HasIndex(f => new { f.CustomerId, f.StockCardId }).IsUnique();
        builder.HasOne(f => f.StockCard).WithMany().HasForeignKey(f => f.StockCardId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class MarketplaceOrderLineConfiguration : IEntityTypeConfiguration<MarketplaceOrderLine>
{
    public void Configure(EntityTypeBuilder<MarketplaceOrderLine> builder)
    {
        builder.ToTable("MarketplaceOrderLine");
        builder.Property(l => l.ExternalBarcode).HasMaxLength(64).IsRequired();
        builder.Property(l => l.Quantity).HasPrecision(18, 4);
        builder.Property(l => l.UnitPrice).HasPrecision(18, 4);
        builder.HasOne(l => l.StockCard).WithMany().HasForeignKey(l => l.StockCardId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class MarketplaceCredentialConfiguration : IEntityTypeConfiguration<MarketplaceCredential>
{
    public void Configure(EntityTypeBuilder<MarketplaceCredential> builder)
    {
        builder.ToTable("MarketplaceCredential");
        builder.Property(c => c.StoreName).HasMaxLength(120).IsRequired();
        builder.Property(c => c.SupplierOrMerchantId).HasMaxLength(64).IsRequired();
        builder.Property(c => c.ApiKey).HasMaxLength(1000).IsRequired();
        builder.Property(c => c.ApiSecret).HasMaxLength(1000).IsRequired();
        builder.Property(c => c.LastErrorMessage).HasMaxLength(500);
        builder.Property(c => c.SyncIntervalMinutes).HasDefaultValue(2);
        builder.HasIndex(c => new { c.CompanyId, c.Channel });
        builder.HasIndex(c => new { c.IsActive, c.NextSyncAt });
    }
}

public class IntegrationLogConfiguration : IEntityTypeConfiguration<IntegrationLog>
{
    public void Configure(EntityTypeBuilder<IntegrationLog> builder)
    {
        builder.ToTable("IntegrationLog");
        builder.Property(l => l.StoreName).HasMaxLength(120).IsRequired();
        builder.Property(l => l.FriendlyMessage).HasMaxLength(500).IsRequired();
        builder.Property(l => l.TechnicalDetail).HasMaxLength(4000);
        builder.HasIndex(l => new { l.CompanyId, l.CreatedAt });
        builder.HasIndex(l => l.MarketplaceCredentialId);
        builder.HasOne<MarketplaceCredential>()
            .WithMany()
            .HasForeignKey(l => l.MarketplaceCredentialId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class MarketplaceStockSyncConfiguration : IEntityTypeConfiguration<MarketplaceStockSync>
{
    public void Configure(EntityTypeBuilder<MarketplaceStockSync> builder)
    {
        builder.Property(s => s.Quantity).HasPrecision(18, 4);
        builder.Property(s => s.Status).HasMaxLength(16).IsRequired();
        builder.HasIndex(s => new { s.CompanyId, s.Status });
    }
}

public class B2CCouponConfiguration : IEntityTypeConfiguration<B2CCoupon>
{
    public void Configure(EntityTypeBuilder<B2CCoupon> builder)
    {
        builder.ToTable("B2CCoupon");
        builder.Property(coupon => coupon.Code).HasMaxLength(40).IsRequired();
        builder.Property(coupon => coupon.DiscountValue).HasPrecision(18, 4);
        builder.Property(coupon => coupon.MinCartTotal).HasPrecision(18, 4);
        builder.HasIndex(coupon => coupon.Code).IsUnique();
    }
}

public class CampaignConfiguration : IEntityTypeConfiguration<Campaign>
{
    public void Configure(EntityTypeBuilder<Campaign> builder)
    {
        builder.ToTable("Campaign");
        builder.Property(campaign => campaign.Name).HasMaxLength(200).IsRequired();
        builder.Property(campaign => campaign.DiscountValue).HasPrecision(18, 4);
        builder.Property(campaign => campaign.MinCartAmount).HasPrecision(18, 4);
        builder.HasIndex(campaign => new { campaign.CompanyId, campaign.IsActive, campaign.StartsAt, campaign.EndsAt });
        builder.HasOne(campaign => campaign.Company).WithMany().HasForeignKey(campaign => campaign.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(campaign => campaign.Targets).WithOne(target => target.Campaign).HasForeignKey(target => target.CampaignId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class CampaignTargetConfiguration : IEntityTypeConfiguration<CampaignTarget>
{
    public void Configure(EntityTypeBuilder<CampaignTarget> builder)
    {
        builder.ToTable("CampaignTarget");
        builder.HasIndex(target => target.CampaignId);
        builder.HasIndex(target => target.StockCardId);
        builder.HasIndex(target => target.CategoryId);
        builder.HasOne(target => target.StockCard).WithMany().HasForeignKey(target => target.StockCardId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(target => target.Category).WithMany().HasForeignKey(target => target.CategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class B2CProductListingConfiguration : IEntityTypeConfiguration<B2CProductListing>
{
    public void Configure(EntityTypeBuilder<B2CProductListing> builder)
    {
        builder.ToTable("B2CProductListings");
        builder.Property(item => item.ExternalSku).HasMaxLength(64);
        builder.Property(item => item.B2CPrice).HasPrecision(18, 4);
        builder.Property(item => item.CompareAtPrice).HasPrecision(18, 4);
        builder.Property(item => item.CustomTitle).HasMaxLength(200);
        builder.Property(item => item.SyncSource).HasMaxLength(40).IsRequired();
        builder.Property(item => item.DisplayOrder).HasDefaultValue(100);
        builder.HasIndex(item => item.ProductId).IsUnique();
        builder.HasIndex(item => item.IsPublished);
        builder.HasOne(item => item.Product).WithMany().HasForeignKey(item => item.ProductId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class B2CCategorySettingConfiguration : IEntityTypeConfiguration<B2CCategorySetting>
{
    public void Configure(EntityTypeBuilder<B2CCategorySetting> builder)
    {
        builder.ToTable("B2CCategorySettings");
        builder.Property(item => item.B2CDisplayName).HasMaxLength(200);
        builder.Property(item => item.CoverImageUrl).HasMaxLength(500);
        builder.Property(item => item.MenuOrder).HasDefaultValue(100);
        builder.HasIndex(item => item.CategoryId).IsUnique();
        builder.HasOne(item => item.Category).WithMany().HasForeignKey(item => item.CategoryId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class B2CIntegrationConfigConfiguration : IEntityTypeConfiguration<B2CIntegrationConfig>
{
    public void Configure(EntityTypeBuilder<B2CIntegrationConfig> builder)
    {
        builder.ToTable("B2CIntegrationConfigs");
        builder.Property(item => item.ApiKeyHash).HasMaxLength(64);
        builder.Property(item => item.ApiKeyLast4).HasMaxLength(4);
        builder.Property(item => item.WebhookUrl).HasMaxLength(500);
        builder.Property(item => item.SyncIntervalMinutes).HasDefaultValue(60);
        builder.Ignore(item => item.AutoCreateListingForNewProducts);
        builder.Property(item => item.HideUncategorizedProducts).HasDefaultValue(true);
        builder.Property(item => item.UseStorePriceWhenB2CPriceZero).HasDefaultValue(true);
        builder.Property(item => item.AllowCustomerCancelBeforeShipment).HasDefaultValue(true);
        builder.Property(item => item.SafetyStockBuffer).HasDefaultValue(0);
        builder.Property(item => item.UnpaidWireTransferCancelHours).HasDefaultValue(0);
        builder.HasIndex(item => item.CompanyId).IsUnique();
        builder.HasIndex(item => item.ApiKeyHash);
        builder.HasOne(item => item.Company).WithMany().HasForeignKey(item => item.CompanyId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class B2CIntegrationLogConfiguration : IEntityTypeConfiguration<B2CIntegrationLog>
{
    public void Configure(EntityTypeBuilder<B2CIntegrationLog> builder)
    {
        builder.ToTable("B2CIntegrationLogs");
        builder.Property(item => item.Source).HasMaxLength(40).IsRequired();
        builder.Property(item => item.Operation).HasMaxLength(80).IsRequired();
        builder.Property(item => item.Detail).HasMaxLength(4000);
        builder.HasIndex(item => new { item.CompanyId, item.CreatedAt });
    }
}
