using Tasko.Domain.Enums;

namespace Tasko.Domain.Entities;

/// <summary>Müşteri ve tedarikçi kartlarının ortak alanları (Logo Cloud Lite kart yapısı, yalnız TL).</summary>
public abstract class PartyCard : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public string Code { get; set; } = string.Empty;

    /// <summary>Muhasebe kategorisi: müşteride 120.01, tedarikçide 320.01.</summary>
    public string AccountCategory { get; set; } = string.Empty;

    /// <summary>Listelerde ve belgelerde görünen ad: şirkette ünvan, kişide ad + soyad.</summary>
    public string Name { get; set; } = string.Empty;

    public PartyKind PartyKind { get; set; } = PartyKind.Company;

    /// <summary>Cari tipi (örn. Distribütör, Bayi, Toptan, Perakende).</summary>
    public string? AccountType { get; set; }

    public string? Sector { get; set; }

    public string? Title { get; set; }

    public string? FirstName { get; set; }

    public string? LastName { get; set; }

    public string? TaxOffice { get; set; }

    /// <summary>Şirkette VKN (10 hane), kişide TCKN (11 hane).</summary>
    public string? TaxNumber { get; set; }

    public bool UsedOnInvoice { get; set; } = true;

    public bool OnlineReconciliation { get; set; }

    public bool IsEInvoiceTaxpayer { get; set; }

    public bool IsEDespatchTaxpayer { get; set; }

    public int PaymentTermDays { get; set; }

    public PaymentMethod? DefaultPaymentMethod { get; set; }

    /// <summary>Cari iskonto yüzdesi (0–100).</summary>
    public decimal DiscountRate { get; set; }

    public bool VatExempt { get; set; }

    public string? EInvoiceUrnPostCode { get; set; }

    public string? MersisNo { get; set; }

    public string? SpendingUnitTaxNumber { get; set; }

    public string? SalesNote { get; set; }

    public int? SalesPriceListId { get; set; }

    public int? PurchasePriceListId { get; set; }

    public string? Note { get; set; }

    public bool IsActive { get; set; } = true;

    public List<PartyAddress> Addresses { get; set; } = [];

    public List<PartyContact> Contacts { get; set; } = [];

    public List<PartyContactPerson> ContactPersons { get; set; } = [];

    public List<PartyBankAccount> BankAccounts { get; set; } = [];

    public List<PartyInfoNote> InfoNotes { get; set; } = [];

    public List<PartyContract> Contracts { get; set; } = [];

    public Company Company { get; set; } = null!;

    public PriceList? SalesPriceList { get; set; }

    public PriceList? PurchasePriceList { get; set; }

    public PartyAddress? PrimaryAddress(PartyAddressType type) =>
        Addresses.FirstOrDefault(address => address.AddressType == type && address.IsPrimary)
        ?? Addresses.FirstOrDefault(address => address.AddressType == type);

    /// <summary>Belgeye gelecek adres: istenen tipin birincili, yoksa birincil fatura adresi.</summary>
    public string? DocumentAddress(PartyAddressType preferred)
    {
        var address = PrimaryAddress(preferred) ?? PrimaryAddress(PartyAddressType.Invoice);
        var text = address?.ToSingleLine();
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    public string? FirstContact(params PartyContactType[] types) =>
        types.Select(type => Contacts.FirstOrDefault(contact => contact.ContactType == type)?.Value)
            .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

    /// <summary>Şirkette ünvandan, kişide ad + soyaddan görünen adı üretir.</summary>
    public void RefreshDisplayName()
    {
        var composed = PartyKind == PartyKind.Person
            ? string.Join(" ", new[] { FirstName, LastName }.Where(part => !string.IsNullOrWhiteSpace(part)).Select(part => part!.Trim()))
            : Title?.Trim();
        if (!string.IsNullOrWhiteSpace(composed))
        {
            Name = composed;
        }
    }
}
