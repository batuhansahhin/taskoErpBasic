using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.Campaigns.Queries.GetCampaigns;

[Authorize(Roles = RoleSets.Channels)]
public record GetCampaignsQuery : IRequest<IReadOnlyList<CampaignDto>>;

[Authorize(Roles = RoleSets.Channels)]
public record GetCampaignQuery(int Id) : IRequest<CampaignDto>;

public class CampaignTargetDto
{
    public int? StockCardId { get; init; }

    public string? StockCardCode { get; init; }

    public string? StockCardName { get; init; }

    public int? CategoryId { get; init; }

    public string? CategoryCode { get; init; }

    public string? CategoryName { get; init; }
}

public class CampaignDto
{
    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public CampaignChannelScope ChannelScope { get; init; }

    public CampaignDiscountType DiscountType { get; init; }

    public decimal DiscountValue { get; init; }

    public int? BuyQuantity { get; init; }

    public int? PayQuantity { get; init; }

    public decimal? MinCartAmount { get; init; }

    public CampaignTargetMode TargetMode { get; init; }

    public DateTimeOffset StartsAt { get; init; }

    public DateTimeOffset EndsAt { get; init; }

    public bool IsActive { get; init; }

    public IReadOnlyList<CampaignTargetDto> Targets { get; init; } = [];
}

public class GetCampaignsQueryHandler : IRequestHandler<GetCampaignsQuery, IReadOnlyList<CampaignDto>>
{
    private readonly IApplicationDbContext _context;

    public GetCampaignsQueryHandler(IApplicationDbContext context) => _context = context;

    public async Task<IReadOnlyList<CampaignDto>> Handle(GetCampaignsQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var rows = await _context.Campaigns.AsNoTracking()
            .Include(campaign => campaign.Targets)
            .ThenInclude(target => target.StockCard)
            .Include(campaign => campaign.Targets)
            .ThenInclude(target => target.Category)
            .Where(campaign => campaign.CompanyId == companyId)
            .ToListAsync(cancellationToken);
        return rows
            .OrderByDescending(campaign => campaign.IsActive)
            .ThenByDescending(campaign => campaign.StartsAt)
            .Select(Map)
            .ToList();
    }

    internal static CampaignDto Map(Domain.Entities.Campaign campaign) => new()
    {
        Id = campaign.Id,
        Name = campaign.Name,
        ChannelScope = campaign.ChannelScope,
        DiscountType = campaign.DiscountType,
        DiscountValue = campaign.DiscountValue,
        BuyQuantity = campaign.BuyQuantity,
        PayQuantity = campaign.PayQuantity,
        MinCartAmount = campaign.MinCartAmount,
        TargetMode = campaign.TargetMode,
        StartsAt = campaign.StartsAt,
        EndsAt = campaign.EndsAt,
        IsActive = campaign.IsActive,
        Targets = campaign.Targets.Select(target => new CampaignTargetDto
        {
            StockCardId = target.StockCardId,
            StockCardCode = target.StockCard?.Code,
            StockCardName = target.StockCard?.Name,
            CategoryId = target.CategoryId,
            CategoryCode = target.Category?.Code,
            CategoryName = target.Category?.Name
        }).ToList()
    };
}

public class GetCampaignQueryHandler : IRequestHandler<GetCampaignQuery, CampaignDto>
{
    private readonly IApplicationDbContext _context;

    public GetCampaignQueryHandler(IApplicationDbContext context) => _context = context;

    public async Task<CampaignDto> Handle(GetCampaignQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var campaign = await _context.Campaigns.AsNoTracking()
            .Include(item => item.Targets)
            .ThenInclude(target => target.StockCard)
            .Include(item => item.Targets)
            .ThenInclude(target => target.Category)
            .SingleOrDefaultAsync(item => item.Id == request.Id && item.CompanyId == companyId, cancellationToken);
        campaign = Guard.Against.NotFound(request.Id, campaign);
        return GetCampaignsQueryHandler.Map(campaign);
    }
}
