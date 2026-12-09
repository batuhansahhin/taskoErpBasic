using Tasko.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Tasko.Infrastructure.Data.Configurations;

public class CashAccountConfiguration : IEntityTypeConfiguration<CashAccount>
{
    public void Configure(EntityTypeBuilder<CashAccount> builder)
    {
        builder.ToTable("CashAccounts");
        builder.Property(account => account.Code).HasMaxLength(32).IsRequired();
        builder.Property(account => account.Name).HasMaxLength(200).IsRequired();
        builder.Property(account => account.AccountCategory).HasMaxLength(32).IsRequired();
        builder.Property(account => account.Description).HasMaxLength(500);

        builder.HasIndex(account => new { account.CompanyId, account.Code }).IsUnique();

        builder.HasOne(account => account.Company)
            .WithMany()
            .HasForeignKey(account => account.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
