using Tasko.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Tasko.Infrastructure.Data.Configurations;

public class FinanceDocumentConfiguration : IEntityTypeConfiguration<FinanceDocument>
{
    public void Configure(EntityTypeBuilder<FinanceDocument> builder)
    {
        builder.ToTable("FinanceDocuments");
        builder.Property(d => d.DocumentNo).HasMaxLength(32).IsRequired();
        builder.Property(d => d.Description).HasMaxLength(500);
        builder.Ignore(d => d.TotalDebit);
        builder.Ignore(d => d.TotalCredit);
        builder.HasIndex(d => new { d.CompanyId, d.DocumentType, d.DocumentNo }).IsUnique();
        builder.HasIndex(d => new { d.CompanyId, d.DocumentDate });
        builder.HasOne(d => d.Company).WithMany().HasForeignKey(d => d.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(d => d.SourceStockDocument).WithMany().HasForeignKey(d => d.SourceStockDocumentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(d => d.Lines).WithOne(l => l.FinanceDocument).HasForeignKey(l => l.FinanceDocumentId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class FinanceDocumentLineConfiguration : IEntityTypeConfiguration<FinanceDocumentLine>
{
    public void Configure(EntityTypeBuilder<FinanceDocumentLine> builder)
    {
        builder.ToTable("FinanceDocumentLines");
        builder.Property(l => l.Debit).HasPrecision(18, 4);
        builder.Property(l => l.Credit).HasPrecision(18, 4);
        builder.Property(l => l.Note).HasMaxLength(250);
        builder.Property(l => l.VatRate).HasPrecision(5, 2);
        builder.Property(l => l.VatAmount).HasPrecision(18, 4);
        builder.Ignore(l => l.AccountId);
        builder.Ignore(l => l.Net);
        builder.HasOne(l => l.Customer).WithMany().HasForeignKey(l => l.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.Supplier).WithMany().HasForeignKey(l => l.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.CashAccount).WithMany().HasForeignKey(l => l.CashAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.BankAccount).WithMany().HasForeignKey(l => l.BankAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.ExpenseCard).WithMany().HasForeignKey(l => l.ExpenseCardId).OnDelete(DeleteBehavior.Restrict);
    }
}
