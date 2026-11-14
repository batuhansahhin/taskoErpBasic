using ErpLite.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ErpLite.Infrastructure.Data.Configurations;

public class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
    public void Configure(EntityTypeBuilder<Company> builder)
    {
        builder.Property(c => c.Code).HasMaxLength(32).IsRequired();
        builder.Property(c => c.Name).HasMaxLength(200).IsRequired();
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

public class StockCardConfiguration : IEntityTypeConfiguration<StockCard>
{
    public void Configure(EntityTypeBuilder<StockCard> builder)
    {
        builder.Property(c => c.Code).HasMaxLength(32).IsRequired();
        builder.Property(c => c.Name).HasMaxLength(200).IsRequired();
        builder.Property(c => c.UnitCode).HasMaxLength(8).IsRequired();
        builder.HasIndex(c => new { c.CompanyId, c.Code }).IsUnique();
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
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
        builder.HasIndex(d => new { d.CompanyId, d.DocumentType, d.DocumentNo }).IsUnique();
        builder.HasOne(d => d.Company).WithMany().HasForeignKey(d => d.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(d => d.Warehouse).WithMany().HasForeignKey(d => d.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(d => d.Lines).WithOne(l => l.StockDocument).HasForeignKey(l => l.StockDocumentId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class StockDocumentLineConfiguration : IEntityTypeConfiguration<StockDocumentLine>
{
    public void Configure(EntityTypeBuilder<StockDocumentLine> builder)
    {
        builder.Property(l => l.Quantity).HasPrecision(18, 4);
        builder.Property(l => l.UnitCost).HasPrecision(18, 2);
        builder.HasOne(l => l.StockCard).WithMany().HasForeignKey(l => l.StockCardId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class StockLedgerEntryConfiguration : IEntityTypeConfiguration<StockLedgerEntry>
{
    public void Configure(EntityTypeBuilder<StockLedgerEntry> builder)
    {
        builder.Property(e => e.Quantity).HasPrecision(18, 4);
        builder.HasIndex(e => e.StockDocumentId);
        builder.HasIndex(e => new { e.StockCardId, e.WarehouseId });
        builder.HasOne<StockDocument>().WithMany().HasForeignKey(e => e.StockDocumentId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CurrentAccountLedgerEntryConfiguration : IEntityTypeConfiguration<CurrentAccountLedgerEntry>
{
    public void Configure(EntityTypeBuilder<CurrentAccountLedgerEntry> builder)
    {
        builder.Property(e => e.Debit).HasPrecision(18, 2);
        builder.Property(e => e.Credit).HasPrecision(18, 2);
        builder.Property(e => e.Description).HasMaxLength(500);
        builder.HasIndex(e => e.StockDocumentId);
        builder.HasOne<StockDocument>().WithMany().HasForeignKey(e => e.StockDocumentId).OnDelete(DeleteBehavior.Restrict);
    }
}
