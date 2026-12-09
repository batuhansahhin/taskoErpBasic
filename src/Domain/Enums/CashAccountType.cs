using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

/// <summary>Kasa kartı tipi. Kredi kartı (POS) ve teminat kasası kapsam dışıdır; değerler kaydırılmaz.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CashAccountType
{
    Cash = 1,
    CompanyCreditCard = 2
}
