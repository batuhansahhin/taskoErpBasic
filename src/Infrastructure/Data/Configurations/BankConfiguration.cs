using Tasko.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Tasko.Infrastructure.Data.Configurations;

public class BankAccountConfiguration : IEntityTypeConfiguration<BankAccount>
{
    public void Configure(EntityTypeBuilder<BankAccount> builder)
    {
        builder.ToTable("BankAccounts");
        builder.Property(account => account.Code).HasMaxLength(32).IsRequired();
        builder.Property(account => account.Name).HasMaxLength(200).IsRequired();
        builder.Property(account => account.OverdraftLimit).HasPrecision(18, 2);

        builder.HasOne(account => account.Bank)
            .WithMany(bank => bank.Accounts)
            .HasForeignKey(account => account.BankId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Property(account => account.Iban).HasMaxLength(34).IsRequired();
        builder.Property(account => account.AccountCategory).HasMaxLength(32).IsRequired().HasDefaultValue("102.01");
        builder.Property(account => account.BranchName).HasMaxLength(120);
        builder.Property(account => account.Description).HasMaxLength(500);

        builder.HasIndex(account => new { account.CompanyId, account.Iban }).IsUnique();
        builder.HasIndex(account => new { account.CompanyId, account.Code }).IsUnique();

        builder.HasOne(account => account.Company)
            .WithMany()
            .HasForeignKey(account => account.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class BankConfiguration : IEntityTypeConfiguration<Bank>
{
    public void Configure(EntityTypeBuilder<Bank> builder)
    {
        builder.ToTable("Banks");
        builder.Property(bank => bank.Code).HasMaxLength(32).IsRequired();
        builder.Property(bank => bank.Name).HasMaxLength(120).IsRequired();
        builder.Property(bank => bank.SwiftCode).HasMaxLength(11);

        builder.HasIndex(bank => new { bank.CompanyId, bank.Code }).IsUnique();
        builder.HasIndex(bank => new { bank.CompanyId, bank.Name }).IsUnique();
        builder.HasIndex(bank => new { bank.CompanyId, bank.SwiftCode }).IsUnique().HasFilter("[SwiftCode] IS NOT NULL");

        builder.HasOne(bank => bank.Company)
            .WithMany()
            .HasForeignKey(bank => bank.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(bank => bank.CardCategory)
            .WithMany()
            .HasForeignKey(bank => bank.CardCategoryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class CardCategoryConfiguration : IEntityTypeConfiguration<CardCategory>
{
    public void Configure(EntityTypeBuilder<CardCategory> builder)
    {
        builder.ToTable("CardCategories");
        builder.Property(category => category.Code).HasMaxLength(32).IsRequired();
        builder.Property(category => category.Name).HasMaxLength(120).IsRequired();

        builder.HasIndex(category => new { category.CompanyId, category.Kind, category.Code }).IsUnique();

        builder.HasOne(category => category.Company)
            .WithMany()
            .HasForeignKey(category => category.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class BankTransactionConfiguration : IEntityTypeConfiguration<BankTransaction>
{
    public void Configure(EntityTypeBuilder<BankTransaction> builder)
    {
        builder.ToTable("BankTransactions");
        builder.Property(tx => tx.Amount).HasPrecision(18, 4);
        builder.Property(tx => tx.DocumentNo).HasMaxLength(40);
        builder.Property(tx => tx.Note).HasMaxLength(500);

        builder.HasIndex(tx => new { tx.CompanyId, tx.BankAccountId, tx.TransactionDate });

        builder.HasOne(tx => tx.Company)
            .WithMany()
            .HasForeignKey(tx => tx.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(tx => tx.BankAccount)
            .WithMany(account => account.Transactions)
            .HasForeignKey(tx => tx.BankAccountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(tx => tx.Customer)
            .WithMany()
            .HasForeignKey(tx => tx.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(tx => tx.Supplier)
            .WithMany()
            .HasForeignKey(tx => tx.SupplierId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(tx => tx.MarketplaceOrder)
            .WithMany()
            .HasForeignKey(tx => tx.MarketplaceOrderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
