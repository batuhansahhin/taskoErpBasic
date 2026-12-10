using Tasko.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Tasko.Infrastructure.Data.Configurations;

public class ExpenseCardConfiguration : IEntityTypeConfiguration<ExpenseCard>
{
    public void Configure(EntityTypeBuilder<ExpenseCard> builder)
    {
        builder.ToTable("ExpenseCards");
        builder.Property(card => card.Code).HasMaxLength(32).IsRequired();
        builder.Property(card => card.Name).HasMaxLength(200).IsRequired();
        builder.Property(card => card.AccountCategory).HasMaxLength(32).IsRequired();
        builder.Property(card => card.PurchaseVatRate).HasPrecision(5, 2);
        builder.Property(card => card.Description).HasMaxLength(500);
        builder.HasIndex(card => new { card.CompanyId, card.Code }).IsUnique();
        builder.HasOne(card => card.Company).WithMany().HasForeignKey(card => card.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
