using Tasko.Domain.Enums;
using Tasko.Domain.Parties;

namespace Tasko.Application.Parties;

/// <summary>Kart alanlarının ortak kuralları: cari tipine göre VKN/TCKN, adres tipi başına tek birincil, IBAN.</summary>
public class PartyCardInputValidator : AbstractValidator<PartyCardInput>
{
    public PartyCardInputValidator()
    {
        RuleFor(v => v.PartyKind).IsInEnum().WithMessage("Cari tipi Şirket ya da Kişi olmalı.");
        RuleFor(v => v.AccountCategory).MaximumLength(16);
        RuleFor(v => v.AccountType).MaximumLength(40);
        RuleFor(v => v.Sector).MaximumLength(80);
        RuleFor(v => v.EInvoiceUrnPostCode).MaximumLength(120);
        RuleFor(v => v.MersisNo).MaximumLength(32);
        RuleFor(v => v.SpendingUnitTaxNumber).MaximumLength(20);
        RuleFor(v => v.SalesNote).MaximumLength(1000);

        When(v => v.PartyKind != PartyKind.Person, () =>
        {
            RuleFor(v => v)
                .Must(v => !string.IsNullOrWhiteSpace(v.Title) || !string.IsNullOrWhiteSpace(v.Name))
                .WithName(nameof(PartyCardInput.Title))
                .WithMessage("Şirket carisinde ünvan zorunludur.");
            RuleFor(v => v.TaxNumber)
                .NotEmpty().WithMessage("Şirket carisinde VKN zorunludur.")
                .Must(PartyIdentityRules.IsValidVkn).WithMessage("VKN 10 hane olmalı ve kontrol hanesi doğru olmalı.");
        });

        When(v => v.PartyKind == PartyKind.Person, () =>
        {
            RuleFor(v => v.FirstName).NotEmpty().WithMessage("Kişi carisinde ad zorunludur.");
            RuleFor(v => v.LastName).NotEmpty().WithMessage("Kişi carisinde soyad zorunludur.");
            RuleFor(v => v.TaxNumber)
                .NotEmpty().WithMessage("Kişi carisinde TC kimlik no zorunludur.")
                .Must(PartyIdentityRules.IsValidTckn).WithMessage("TC kimlik no 11 hane olmalı ve kontrol haneleri doğru olmalı.");
        });

        RuleFor(v => v.Name).MaximumLength(200);
        RuleFor(v => v.Title).MaximumLength(200);
        RuleFor(v => v.FirstName).MaximumLength(80);
        RuleFor(v => v.LastName).MaximumLength(80);
        RuleFor(v => v.TaxOffice).MaximumLength(80);
        RuleFor(v => v.Note).MaximumLength(1000);
        RuleFor(v => v.PaymentTermDays).InclusiveBetween(0, 365).WithMessage("Vade gün 0 ile 365 arasında olmalı.");
        RuleFor(v => v.DiscountRate).InclusiveBetween(0, 100).WithMessage("Cari iskonto 0 ile 100 arasında olmalı.");
        RuleFor(v => v.DefaultPaymentMethod).IsInEnum();

        RuleFor(v => v.Addresses)
            .Must(list => list.Where(a => a.IsPrimary).GroupBy(a => a.AddressType).All(group => group.Count() == 1))
            .WithMessage("Her adres tipinde yalnız bir birincil adres olabilir.");
        RuleForEach(v => v.Addresses).ChildRules(address =>
        {
            address.RuleFor(a => a.AddressType).IsInEnum();
            address.RuleFor(a => a)
                .Must(a => !string.IsNullOrWhiteSpace(a.City) || !string.IsNullOrWhiteSpace(a.FreeText))
                .WithName("Adres")
                .WithMessage("Adreste il ya da serbest adres zorunludur.");
            address.RuleFor(a => a.Country).MaximumLength(60);
            address.RuleFor(a => a.City).MaximumLength(80);
            address.RuleFor(a => a.District).MaximumLength(80);
            address.RuleFor(a => a.Neighbourhood).MaximumLength(120);
            address.RuleFor(a => a.Street).MaximumLength(160);
            address.RuleFor(a => a.BuildingNo).MaximumLength(20);
            address.RuleFor(a => a.DoorNo).MaximumLength(20);
            address.RuleFor(a => a.FreeText).MaximumLength(500);
            address.RuleFor(a => a.PostalCode).MaximumLength(10);
        });

        RuleForEach(v => v.Contacts).ChildRules(contact =>
        {
            contact.RuleFor(c => c.ContactType).IsInEnum();
            contact.RuleFor(c => c.Value).NotEmpty().WithMessage("İletişim bilgisi boş olamaz.").MaximumLength(120);
            contact.RuleFor(c => c.Value).EmailAddress().When(c => c.ContactType == PartyContactType.Email)
                .WithMessage("E-posta adresi geçersiz.");
        });

        RuleForEach(v => v.ContactPersons).ChildRules(person =>
        {
            person.RuleFor(p => p.FullName).NotEmpty().WithMessage("Yetkili kişi adı zorunludur.").MaximumLength(120);
            person.RuleFor(p => p.Department).MaximumLength(80);
            person.RuleFor(p => p.Role).MaximumLength(80);
            person.RuleFor(p => p.Phone).MaximumLength(32);
            person.RuleFor(p => p.MobilePhone).MaximumLength(32);
            person.RuleFor(p => p.Email).MaximumLength(120).EmailAddress().When(p => !string.IsNullOrWhiteSpace(p.Email))
                .WithMessage("Yetkili e-posta adresi geçersiz.");
        });

        RuleForEach(v => v.BankAccounts).ChildRules(bank =>
        {
            bank.RuleFor(b => b.BankName).NotEmpty().WithMessage("Banka adı zorunludur.").MaximumLength(80);
            bank.RuleFor(b => b.BranchName).MaximumLength(80);
            bank.RuleFor(b => b.Iban).Must(PartyIdentityRules.IsValidIban)
                .WithMessage("IBAN TR ile başlayan 26 karakter olmalı ve kontrol hanesi doğru olmalı.");
        });

        RuleForEach(v => v.InfoNotes).ChildRules(note =>
        {
            note.RuleFor(n => n.Reason).MaximumLength(120);
            note.RuleFor(n => n.StaffName).MaximumLength(120);
            note.RuleFor(n => n.Content).MaximumLength(1000);
        });

        RuleForEach(v => v.Contracts).ChildRules(contract =>
        {
            contract.RuleFor(c => c.ContractNo).NotEmpty().WithMessage("Sözleşme no zorunludur.").MaximumLength(60);
            contract.RuleFor(c => c.Amount).GreaterThanOrEqualTo(0).WithMessage("Sözleşme tutarı negatif olamaz.");
            contract.RuleFor(c => c)
                .Must(c => !c.StartDate.HasValue || !c.EndDate.HasValue || c.EndDate.Value >= c.StartDate.Value)
                .WithName("EndDate")
                .WithMessage("Sözleşme bitiş tarihi başlangıç tarihinden önce olamaz.");
        });
    }
}
