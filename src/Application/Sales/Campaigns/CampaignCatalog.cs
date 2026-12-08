using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.Campaigns;

internal static class CampaignCatalog
{
    public static async Task<List<Campaign>> LoadActiveAsync(
        IApplicationDbContext context,
        int companyId,
        CampaignChannelScope channel,
        DateTimeOffset utcNow,
        CancellationToken cancellationToken)
    {
        var rows = await context.Campaigns.AsNoTracking()
            .Include(campaign => campaign.Targets)
            .Where(campaign => campaign.CompanyId == companyId && campaign.IsActive)
            .ToListAsync(cancellationToken);
        return rows
            .Where(campaign => campaign.StartsAt <= utcNow
                && campaign.EndsAt >= utcNow
                && (campaign.ChannelScope == CampaignChannelScope.All || campaign.ChannelScope == channel))
            .ToList();
    }

    public static async Task<Dictionary<int, decimal>> OnHandByCardAsync(
        IApplicationDbContext context,
        int companyId,
        IReadOnlyList<int> cardIds,
        CancellationToken cancellationToken)
    {
        if (cardIds.Count == 0)
        {
            return [];
        }

        return await context.StockBalances.AsNoTracking()
            .Where(balance => balance.CompanyId == companyId && cardIds.Contains(balance.StockCardId))
            .GroupBy(balance => balance.StockCardId)
            .Select(group => new { StockCardId = group.Key, Quantity = group.Sum(item => item.Quantity) })
            .ToDictionaryAsync(row => row.StockCardId, row => row.Quantity, cancellationToken);
    }
}
