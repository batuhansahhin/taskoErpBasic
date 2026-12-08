using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.Campaigns;

public record CampaignQuote(decimal SalePrice, decimal? CompareAtPrice, string? CampaignName);

public static class CampaignPricing
{
    public static CampaignQuote ApplyBest(
        decimal listPrice,
        StockCard card,
        IReadOnlyList<Campaign> campaigns,
        IReadOnlyDictionary<int, decimal> onHandByCard,
        DateTimeOffset utcNow,
        CampaignChannelScope channel,
        decimal? cartTotal = null)
    {
        if (listPrice <= 0 || campaigns.Count == 0)
        {
            return new CampaignQuote(listPrice, null, null);
        }

        CampaignQuote? best = null;
        foreach (var campaign in campaigns)
        {
            if (!IsActiveForChannel(campaign, utcNow, channel))
            {
                continue;
            }

            if (!MatchesTarget(campaign, card, onHandByCard, utcNow))
            {
                continue;
            }

            if (campaign.DiscountType == CampaignDiscountType.CartThreshold
                && (cartTotal is null || cartTotal < (campaign.MinCartAmount ?? 0m)))
            {
                continue;
            }

            var sale = DiscountedUnitPrice(listPrice, campaign);
            if (sale >= listPrice)
            {
                continue;
            }

            var quote = new CampaignQuote(sale, listPrice, campaign.Name);
            if (best is null || quote.SalePrice < best.SalePrice)
            {
                best = quote;
            }
        }

        return best ?? new CampaignQuote(listPrice, null, null);
    }

    public static bool IsActiveForChannel(Campaign campaign, DateTimeOffset utcNow, CampaignChannelScope channel)
    {
        if (!campaign.IsActive || campaign.StartsAt > utcNow || campaign.EndsAt < utcNow)
        {
            return false;
        }

        return campaign.ChannelScope == CampaignChannelScope.All || campaign.ChannelScope == channel;
    }

    public static bool MatchesTarget(
        Campaign campaign,
        StockCard card,
        IReadOnlyDictionary<int, decimal> onHandByCard,
        DateTimeOffset utcNow)
    {
        return campaign.TargetMode switch
        {
            CampaignTargetMode.SelectedProducts => campaign.Targets.Any(target => target.StockCardId == card.Id),
            CampaignTargetMode.SelectedCategories => campaign.Targets.Any(target => target.CategoryId == card.CategoryId),
            CampaignTargetMode.NewArrivals => card.Created >= utcNow.AddDays(-15),
            CampaignTargetMode.SlowMovingStock => onHandByCard.GetValueOrDefault(card.Id) > 10m,
            _ => false
        };
    }

    public static decimal DiscountedUnitPrice(decimal listPrice, Campaign campaign)
    {
        var sale = campaign.DiscountType switch
        {
            CampaignDiscountType.Percentage => listPrice * (1m - campaign.DiscountValue / 100m),
            CampaignDiscountType.FixedAmount => listPrice - campaign.DiscountValue,
            CampaignDiscountType.BuyXPayY => BuyXPayYUnit(listPrice, campaign.BuyQuantity, campaign.PayQuantity),
            CampaignDiscountType.CartThreshold => campaign.DiscountValue > 0 && campaign.DiscountValue <= 100
                ? listPrice * (1m - campaign.DiscountValue / 100m)
                : listPrice - Math.Abs(campaign.DiscountValue),
            _ => listPrice
        };

        if (sale < 0)
        {
            sale = 0m;
        }

        return Math.Round(sale, 2, MidpointRounding.AwayFromZero);
    }

    private static decimal BuyXPayYUnit(decimal listPrice, int? buyQuantity, int? payQuantity)
    {
        if (buyQuantity is not > 0 || payQuantity is not >= 0 || payQuantity > buyQuantity)
        {
            return listPrice;
        }

        return listPrice * payQuantity.Value / buyQuantity.Value;
    }
}
