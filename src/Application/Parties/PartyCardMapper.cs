using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Parties;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Parties;

/// <summary>Kart alanlarının elle eşlenmesi (komut → varlık, varlık → detay).</summary>
public static class PartyCardMapper
{
    public static async Task ApplyAsync(
        IApplicationDbContext context,
        int companyId,
        PartyCard card,
        PartyCardInput input,
        string defaultCategory,
        CancellationToken cancellationToken)
    {
        await EnsurePriceListAsync(context, companyId, input.SalesPriceListId, PriceKind.Sales, nameof(input.SalesPriceListId), cancellationToken);
        await EnsurePriceListAsync(context, companyId, input.PurchasePriceListId, PriceKind.Purchase, nameof(input.PurchasePriceListId), cancellationToken);

        card.PartyKind = input.PartyKind == 0 ? PartyKind.Company : input.PartyKind;
        card.AccountCategory = Clean(input.AccountCategory) ?? defaultCategory;
        card.Title = card.PartyKind == PartyKind.Company ? Clean(input.Title) ?? Clean(input.Name) : null;
        card.FirstName = card.PartyKind == PartyKind.Person ? Clean(input.FirstName) : null;
        card.LastName = card.PartyKind == PartyKind.Person ? Clean(input.LastName) : null;
        card.Name = Clean(input.Name) ?? string.Empty;
        card.RefreshDisplayName();
        card.TaxOffice = Clean(input.TaxOffice);
        card.TaxNumber = Clean(input.TaxNumber);
        card.UsedOnInvoice = input.UsedOnInvoice;
        card.OnlineReconciliation = input.OnlineReconciliation;
        card.IsEInvoiceTaxpayer = input.IsEInvoiceTaxpayer;
        card.IsEDespatchTaxpayer = input.IsEDespatchTaxpayer;
        card.PaymentTermDays = input.PaymentTermDays;
        card.DefaultPaymentMethod = input.DefaultPaymentMethod;
        card.DiscountRate = input.DiscountRate;
        card.SalesPriceListId = input.SalesPriceListId is > 0 ? input.SalesPriceListId : null;
        card.PurchasePriceListId = input.PurchasePriceListId is > 0 ? input.PurchasePriceListId : null;
        card.Note = Clean(input.Note);

        card.Addresses = input.Addresses.Select(ToEntity).ToList();
        foreach (var group in card.Addresses.GroupBy(address => address.AddressType))
        {
            if (!group.Any(address => address.IsPrimary))
            {
                group.First().IsPrimary = true;
            }
        }

        card.Contacts = input.Contacts
            .Where(contact => !string.IsNullOrWhiteSpace(contact.Value))
            .Select(contact => new PartyContact { ContactType = contact.ContactType, Value = contact.Value.Trim() })
            .ToList();
        card.ContactPersons = input.ContactPersons
            .Select(person => new PartyContactPerson
            {
                FullName = person.FullName.Trim(),
                Role = Clean(person.Role),
                Phone = Clean(person.Phone),
                Email = Clean(person.Email)
            })
            .ToList();
        card.BankAccounts = input.BankAccounts
            .Select(bank => new PartyBankAccount { BankName = bank.BankName.Trim(), Iban = PartyIdentityRules.NormalizeIban(bank.Iban) })
            .ToList();
    }

    public static TDto Fill<TDto>(TDto dto, PartyCard card)
        where TDto : PartyCardDetailDto
    {
        dto.Id = card.Id;
        dto.Code = card.Code;
        dto.AccountCategory = card.AccountCategory;
        dto.Name = card.Name;
        dto.PartyKind = card.PartyKind;
        dto.Title = card.Title;
        dto.FirstName = card.FirstName;
        dto.LastName = card.LastName;
        dto.TaxOffice = card.TaxOffice;
        dto.TaxNumber = card.TaxNumber;
        dto.UsedOnInvoice = card.UsedOnInvoice;
        dto.OnlineReconciliation = card.OnlineReconciliation;
        dto.IsEInvoiceTaxpayer = card.IsEInvoiceTaxpayer;
        dto.IsEDespatchTaxpayer = card.IsEDespatchTaxpayer;
        dto.PaymentTermDays = card.PaymentTermDays;
        dto.DefaultPaymentMethod = card.DefaultPaymentMethod;
        dto.DiscountRate = card.DiscountRate;
        dto.SalesPriceListId = card.SalesPriceListId;
        dto.PurchasePriceListId = card.PurchasePriceListId;
        dto.Note = card.Note;
        dto.IsActive = card.IsActive;
        dto.Addresses = card.Addresses.Select(address => new PartyAddressDto
        {
            AddressType = address.AddressType,
            IsPrimary = address.IsPrimary,
            Country = address.Country,
            City = address.City,
            District = address.District,
            Neighbourhood = address.Neighbourhood,
            Street = address.Street,
            BuildingNo = address.BuildingNo,
            DoorNo = address.DoorNo,
            FreeText = address.FreeText,
            PostalCode = address.PostalCode
        }).ToList();
        dto.Contacts = card.Contacts.Select(contact => new PartyContactDto { ContactType = contact.ContactType, Value = contact.Value }).ToList();
        dto.ContactPersons = card.ContactPersons.Select(person => new PartyContactPersonDto
        {
            FullName = person.FullName,
            Role = person.Role,
            Phone = person.Phone,
            Email = person.Email
        }).ToList();
        dto.BankAccounts = card.BankAccounts.Select(bank => new PartyBankAccountDto { BankName = bank.BankName, Iban = bank.Iban }).ToList();
        return dto;
    }

    private static PartyAddress ToEntity(PartyAddressDto address) => new()
    {
        AddressType = address.AddressType,
        IsPrimary = address.IsPrimary,
        Country = Clean(address.Country) ?? "Türkiye",
        City = Clean(address.City),
        District = Clean(address.District),
        Neighbourhood = Clean(address.Neighbourhood),
        Street = Clean(address.Street),
        BuildingNo = Clean(address.BuildingNo),
        DoorNo = Clean(address.DoorNo),
        FreeText = Clean(address.FreeText),
        PostalCode = Clean(address.PostalCode)
    };

    private static async Task EnsurePriceListAsync(
        IApplicationDbContext context,
        int companyId,
        int? priceListId,
        PriceKind kind,
        string field,
        CancellationToken cancellationToken)
    {
        if (priceListId is not > 0)
        {
            return;
        }

        var exists = await context.PriceLists.AnyAsync(
            list => list.Id == priceListId && list.CompanyId == companyId && list.Kind == kind,
            cancellationToken);
        if (!exists)
        {
            var label = kind == PriceKind.Sales ? "Satış" : "Alış";
            throw new ValidationException([new ValidationFailure(field, $"{label} fiyat listesi bulunamadı.")]);
        }
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
