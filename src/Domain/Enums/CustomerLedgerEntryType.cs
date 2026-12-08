using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

/// <summary>
/// Müşteri veresiye defteri satırı. Borç artışı pozitif, tahsilat negatiftir.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CustomerLedgerEntryType
{
    CreditSale = 1,

    Collection = 2,

    ReturnCredit = 3,

    OpeningBalance = 4
}
