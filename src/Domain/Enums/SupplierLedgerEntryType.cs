using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

/// <summary>
/// Tedarikçi cari defteri. Borç (bize borçlu olduğumuz tutar) pozitif, ödeme negatiftir.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SupplierLedgerEntryType
{
    PurchasePayable = 1,

    Payment = 2,

    OpeningBalance = 3
}
