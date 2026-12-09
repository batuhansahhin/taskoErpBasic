using Tasko.Domain.Enums;

namespace Tasko.Domain.Entities;

/// <summary>Cari kart adresi. Müşteri ve tedarikçi kartlarında ayrı tabloya yazılır.</summary>
public class PartyAddress
{
    public PartyAddressType AddressType { get; set; } = PartyAddressType.Invoice;

    public bool IsPrimary { get; set; }

    public string Country { get; set; } = "Türkiye";

    public string? City { get; set; }

    public string? District { get; set; }

    public string? Neighbourhood { get; set; }

    public string? Street { get; set; }

    public string? BuildingNo { get; set; }

    public string? DoorNo { get; set; }

    public string? FreeText { get; set; }

    public string? PostalCode { get; set; }

    /// <summary>Belgeye kopyalanan tek satırlık adres.</summary>
    public string ToSingleLine()
    {
        var street = string.Join(" ", new[]
        {
            Neighbourhood,
            Street,
            string.IsNullOrWhiteSpace(BuildingNo) ? null : $"No:{BuildingNo.Trim()}",
            string.IsNullOrWhiteSpace(DoorNo) ? null : $"D:{DoorNo.Trim()}"
        }.Where(part => !string.IsNullOrWhiteSpace(part)).Select(part => part!.Trim()));
        var region = string.Join(" / ", new[] { District, City }
            .Where(part => !string.IsNullOrWhiteSpace(part)).Select(part => part!.Trim()));
        var parts = new[] { street, FreeText?.Trim(), PostalCode?.Trim(), region, Country == "Türkiye" ? null : Country }
            .Where(part => !string.IsNullOrWhiteSpace(part));
        return string.Join(", ", parts);
    }
}
