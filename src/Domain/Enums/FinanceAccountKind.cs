using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

/// <summary>Finans fişi satırının bağlandığı kart türü. Değerler kaydırılmaz.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum FinanceAccountKind
{
    Customer = 1,

    Supplier = 2,

    Cash = 3,

    Bank = 4,

    /// <summary>Masraf kartı; yalnız masraf fişinin detayında.</summary>
    Expense = 5
}
