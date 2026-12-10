using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

/// <summary>Vitrin siparişinin teslim şekli. Sayısal değerler kaydırılmaz.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DeliveryMethod
{
    /// <summary>Taşıyıcı (kargo) ile adrese teslim.</summary>
    Cargo = 1,

    /// <summary>Müşteri mağazadan teslim alır; kargo ücreti ve taşıyıcı yoktur.</summary>
    StorePickup = 2
}
