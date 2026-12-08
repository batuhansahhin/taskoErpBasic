using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CampaignDiscountType
{
    Percentage = 1,
    FixedAmount = 2,
    BuyXPayY = 3,
    CartThreshold = 4
}
