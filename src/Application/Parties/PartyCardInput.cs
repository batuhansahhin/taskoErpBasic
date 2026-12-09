using Tasko.Domain.Enums;

namespace Tasko.Application.Parties;

/// <summary>Müşteri ve tedarikçi kartı oluşturma / güncelleme komutlarının ortak alanları.</summary>
public abstract record PartyCardInput
{
    /// <summary>Şirkette ünvan boşsa ünvan olarak kullanılır.</summary>
    public string Name { get; init; } = string.Empty;

    public PartyKind PartyKind { get; init; } = PartyKind.Company;

    public string? AccountCategory { get; init; }

    public string? AccountType { get; init; }

    public string? Title { get; init; }

    public string? FirstName { get; init; }

    public string? LastName { get; init; }

    public string? TaxOffice { get; init; }

    public string? TaxNumber { get; init; }

    public string? Sector { get; init; }

    public bool UsedOnInvoice { get; init; } = true;

    public bool OnlineReconciliation { get; init; }

    public bool IsEInvoiceTaxpayer { get; init; }

    public bool IsEDespatchTaxpayer { get; init; }

    public string? EInvoiceUrnPostCode { get; init; }

    public string? MersisNo { get; init; }

    public string? SpendingUnitTaxNumber { get; init; }

    public string? SalesNote { get; init; }

    public int PaymentTermDays { get; init; }

    public PaymentMethod? DefaultPaymentMethod { get; init; }

    public decimal DiscountRate { get; init; }

    public bool VatExempt { get; init; }

    public int? SalesPriceListId { get; init; }

    public int? PurchasePriceListId { get; init; }

    public string? Note { get; init; }

    public IReadOnlyList<PartyAddressDto> Addresses { get; init; } = [];

    public IReadOnlyList<PartyContactDto> Contacts { get; init; } = [];

    public IReadOnlyList<PartyContactPersonDto> ContactPersons { get; init; } = [];

    public IReadOnlyList<PartyBankAccountDto> BankAccounts { get; init; } = [];

    public IReadOnlyList<PartyInfoNoteDto> InfoNotes { get; init; } = [];

    public IReadOnlyList<PartyContractDto> Contracts { get; init; } = [];
}

public record PartyAddressDto
{
    public PartyAddressType AddressType { get; init; } = PartyAddressType.Invoice;

    public bool IsPrimary { get; init; }

    public string? Country { get; init; }

    public string? City { get; init; }

    public string? District { get; init; }

    public string? Neighbourhood { get; init; }

    public string? Street { get; init; }

    public string? BuildingNo { get; init; }

    public string? DoorNo { get; init; }

    public string? FreeText { get; init; }

    public string? PostalCode { get; init; }
}

public record PartyContactDto
{
    public PartyContactType ContactType { get; init; } = PartyContactType.Mobile;

    public string Value { get; init; } = string.Empty;
}

public record PartyContactPersonDto
{
    public string FullName { get; init; } = string.Empty;

    public string? Department { get; init; }

    public string? Role { get; init; }

    public string? Phone { get; init; }

    public string? MobilePhone { get; init; }

    public string? Email { get; init; }

    public bool IsActive { get; init; } = true;
}

public record PartyBankAccountDto
{
    public string BankName { get; init; } = string.Empty;

    public string? BranchName { get; init; }

    public string Iban { get; init; } = string.Empty;

    public bool IsActive { get; init; } = true;
}

public record PartyInfoNoteDto
{
    public string? Reason { get; init; }

    public DateOnly NoteDate { get; init; }

    public string? StaffName { get; init; }

    public bool Alert { get; init; }

    public bool IsActive { get; init; } = true;

    public string? Content { get; init; }
}

public record PartyContractDto
{
    public string ContractNo { get; init; } = string.Empty;

    public DateOnly? StartDate { get; init; }

    public DateOnly? EndDate { get; init; }

    public decimal Amount { get; init; }
}

/// <summary>Kart detayının ortak alanları; müşteri ve tedarikçi detay DTO'ları bundan türer.</summary>
public abstract class PartyCardDetailDto
{
    public int Id { get; set; }

    public string Code { get; set; } = string.Empty;

    public string AccountCategory { get; set; } = string.Empty;

    public string? AccountType { get; set; }

    public string Name { get; set; } = string.Empty;

    public PartyKind PartyKind { get; set; }

    public string? Title { get; set; }

    public string? FirstName { get; set; }

    public string? LastName { get; set; }

    public string? TaxOffice { get; set; }

    public string? TaxNumber { get; set; }

    public string? Sector { get; set; }

    public bool UsedOnInvoice { get; set; }

    public bool OnlineReconciliation { get; set; }

    public bool IsEInvoiceTaxpayer { get; set; }

    public bool IsEDespatchTaxpayer { get; set; }

    public string? EInvoiceUrnPostCode { get; set; }

    public string? MersisNo { get; set; }

    public string? SpendingUnitTaxNumber { get; set; }

    public string? SalesNote { get; set; }

    public int PaymentTermDays { get; set; }

    public PaymentMethod? DefaultPaymentMethod { get; set; }

    public decimal DiscountRate { get; set; }

    public bool VatExempt { get; set; }

    public int? SalesPriceListId { get; set; }

    public int? PurchasePriceListId { get; set; }

    public string? Note { get; set; }

    public bool IsActive { get; set; }

    public bool CodeLocked { get; set; }

    public IReadOnlyList<PartyAddressDto> Addresses { get; set; } = [];

    public IReadOnlyList<PartyContactDto> Contacts { get; set; } = [];

    public IReadOnlyList<PartyContactPersonDto> ContactPersons { get; set; } = [];

    public IReadOnlyList<PartyBankAccountDto> BankAccounts { get; set; } = [];

    public IReadOnlyList<PartyInfoNoteDto> InfoNotes { get; set; } = [];

    public IReadOnlyList<PartyContractDto> Contracts { get; set; } = [];
}
