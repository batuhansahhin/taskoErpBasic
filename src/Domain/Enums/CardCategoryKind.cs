using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

/// <summary>Kart kategorisinin ait olduğu kart türü. Yeni tür açık sayıyla sona eklenir.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CardCategoryKind
{
    Bank = 1
}
