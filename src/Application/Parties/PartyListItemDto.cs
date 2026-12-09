using Tasko.Domain.Enums;

namespace Tasko.Application.Parties;

/// <summary>Müşteri / tedarikçi listesi ortak satırı (kolon filtresi ve sıralama için).</summary>
public abstract class PartyListItemDto
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public PartyKind PartyKind { get; init; }

    public string AccountCategory { get; init; } = string.Empty;

    public string? TaxNumber { get; init; }

    public string? Phone { get; init; }

    public bool IsEInvoiceTaxpayer { get; init; }

    public bool IsEDespatchTaxpayer { get; init; }

    public bool IsActive { get; init; }

    /// <summary>Pozitif: cari bize borçlu (müşteri) ya da biz cariye borçluyuz (tedarikçi).</summary>
    public decimal Balance { get; set; }
}
