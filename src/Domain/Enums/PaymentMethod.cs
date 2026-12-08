using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PaymentMethod
{
    Cash = 1,

    Card = 2,

    /// <summary>Veresiye. Tutar müşteri defterine borç olarak yazılır.</summary>
    Credit = 3,

    /// <summary>Havale veya EFT. Kasa toplamına yazılmaz.</summary>
    Transfer = 4
}
