using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CampaignTargetMode
{
    SelectedProducts = 1,
    SelectedCategories = 2,
    NewArrivals = 3,
    SlowMovingStock = 4
}
