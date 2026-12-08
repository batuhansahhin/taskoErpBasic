using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Tasko.Domain.Entities;

namespace Tasko.Infrastructure.Data.Configurations;

public class PriceListConfiguration : IEntityTypeConfiguration<PriceList>
{
    public void Configure(EntityTypeBuilder<PriceList> builder)
    {
        builder.Property(p => p.Code).HasMaxLength(32).IsRequired();
        builder.Property(p => p.Name).HasMaxLength(200).IsRequired();
        builder.Property(p => p.CurrencyCode).HasMaxLength(8).IsRequired();
        builder.Property(p => p.Description).HasMaxLength(500);
        builder.HasIndex(p => new { p.CompanyId, p.Code }).IsUnique();
        builder.HasIndex(p => new { p.CompanyId, p.Kind, p.IsActive });
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class PriceListItemConfiguration : IEntityTypeConfiguration<PriceListItem>
{
    public void Configure(EntityTypeBuilder<PriceListItem> builder)
    {
        builder.Property(i => i.UnitPrice).HasPrecision(18, 4);
        builder.Property(i => i.DiscountRate).HasPrecision(5, 2);
        builder.HasIndex(i => new { i.PriceListId, i.StockCardId }).IsUnique();
        builder.HasOne(i => i.PriceList).WithMany(p => p.Items).HasForeignKey(i => i.PriceListId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(i => i.StockCard).WithMany().HasForeignKey(i => i.StockCardId).OnDelete(DeleteBehavior.Restrict);
    }
}
