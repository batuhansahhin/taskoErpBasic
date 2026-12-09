using Tasko.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Tasko.Infrastructure.Data.Configurations;

/// <summary>Müşteri ve tedarikçi kartlarının ortak eşlemesi; alt listeler her kart tipi için ayrı tabloya yazılır.</summary>
internal static class PartyCardConfiguration
{
    public static void Configure<TParty>(EntityTypeBuilder<TParty> builder, string prefix)
        where TParty : PartyCard
    {
        builder.Property(p => p.Code).HasMaxLength(16).IsRequired();
        builder.Property(p => p.AccountCategory).HasMaxLength(16).IsRequired();
        builder.Property(p => p.Name).HasMaxLength(200).IsRequired();
        builder.Property(p => p.AccountType).HasMaxLength(60);
        builder.Property(p => p.Sector).HasMaxLength(100);
        builder.Property(p => p.Title).HasMaxLength(200);
        builder.Property(p => p.FirstName).HasMaxLength(80);
        builder.Property(p => p.LastName).HasMaxLength(80);
        builder.Property(p => p.TaxOffice).HasMaxLength(80);
        builder.Property(p => p.TaxNumber).HasMaxLength(11);
        builder.Property(p => p.DiscountRate).HasPrecision(5, 2);
        builder.Property(p => p.EInvoiceUrnPostCode).HasMaxLength(150);
        builder.Property(p => p.MersisNo).HasMaxLength(32);
        builder.Property(p => p.SpendingUnitTaxNumber).HasMaxLength(20);
        builder.Property(p => p.SalesNote).HasMaxLength(500);
        builder.Property(p => p.Note).HasMaxLength(1000);
        builder.HasIndex(p => new { p.CompanyId, p.Code }).IsUnique();
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.SalesPriceList).WithMany().HasForeignKey(p => p.SalesPriceListId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.PurchasePriceList).WithMany().HasForeignKey(p => p.PurchasePriceListId).OnDelete(DeleteBehavior.Restrict);

        builder.OwnsMany(p => p.Addresses, address =>
        {
            address.ToTable($"{prefix}Addresses");
            address.Property<int>("Id");
            address.HasKey("Id");
            address.Property(a => a.Country).HasMaxLength(60).IsRequired();
            address.Property(a => a.City).HasMaxLength(80);
            address.Property(a => a.District).HasMaxLength(80);
            address.Property(a => a.Neighbourhood).HasMaxLength(120);
            address.Property(a => a.Street).HasMaxLength(160);
            address.Property(a => a.BuildingNo).HasMaxLength(20);
            address.Property(a => a.DoorNo).HasMaxLength(20);
            address.Property(a => a.FreeText).HasMaxLength(500);
            address.Property(a => a.PostalCode).HasMaxLength(10);
        });
        builder.OwnsMany(p => p.Contacts, contact =>
        {
            contact.ToTable($"{prefix}Contacts");
            contact.Property<int>("Id");
            contact.HasKey("Id");
            contact.Property(c => c.Value).HasMaxLength(120).IsRequired();
        });
        builder.OwnsMany(p => p.ContactPersons, person =>
        {
            person.ToTable($"{prefix}ContactPersons");
            person.Property<int>("Id");
            person.HasKey("Id");
            person.Property(c => c.FullName).HasMaxLength(120).IsRequired();
            person.Property(c => c.Department).HasMaxLength(100);
            person.Property(c => c.Role).HasMaxLength(80);
            person.Property(c => c.Phone).HasMaxLength(32);
            person.Property(c => c.MobilePhone).HasMaxLength(32);
            person.Property(c => c.Email).HasMaxLength(120);
        });
        builder.OwnsMany(p => p.BankAccounts, bank =>
        {
            bank.ToTable($"{prefix}BankAccounts");
            bank.Property<int>("Id");
            bank.HasKey("Id");
            bank.Property(b => b.BankName).HasMaxLength(80).IsRequired();
            bank.Property(b => b.BranchName).HasMaxLength(120);
            bank.Property(b => b.Iban).HasMaxLength(34).IsRequired();
        });
        builder.OwnsMany(p => p.InfoNotes, note =>
        {
            note.ToTable($"{prefix}InfoNotes");
            note.Property<int>("Id");
            note.HasKey("Id");
            note.Property(n => n.Reason).HasMaxLength(200).IsRequired();
            note.Property(n => n.StaffName).HasMaxLength(120);
            note.Property(n => n.Content).HasMaxLength(500);
        });
        builder.OwnsMany(p => p.Contracts, contract =>
        {
            contract.ToTable($"{prefix}Contracts");
            contract.Property<int>("Id");
            contract.HasKey("Id");
            contract.Property(c => c.ContractNo).HasMaxLength(64).IsRequired();
            contract.Property(c => c.Amount).HasPrecision(18, 2);
        });
    }
}
