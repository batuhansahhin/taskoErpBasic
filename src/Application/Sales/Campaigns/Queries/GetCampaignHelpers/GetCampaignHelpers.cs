using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Sales.Campaigns.Queries.GetCampaignHelpers;

[Authorize(Roles = RoleSets.Channels)]
public record GetSlowMovingProductsQuery(decimal MinStock = 10m) : IRequest<IReadOnlyList<CampaignHelperProductDto>>;

[Authorize(Roles = RoleSets.Channels)]
public record GetNewArrivalProductsQuery(int Days = 15) : IRequest<IReadOnlyList<CampaignHelperProductDto>>;

public class CampaignHelperProductDto
{
    public int StockCardId { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public decimal OnHand { get; init; }
}

public class GetSlowMovingProductsQueryHandler : IRequestHandler<GetSlowMovingProductsQuery, IReadOnlyList<CampaignHelperProductDto>>
{
    private readonly IApplicationDbContext _context;

    public GetSlowMovingProductsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<CampaignHelperProductDto>> Handle(GetSlowMovingProductsQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var balances = await _context.StockBalances.AsNoTracking()
            .Where(balance => balance.CompanyId == companyId)
            .GroupBy(balance => balance.StockCardId)
            .Select(group => new { StockCardId = group.Key, OnHand = group.Sum(item => item.Quantity) })
            .Where(row => row.OnHand > request.MinStock)
            .ToListAsync(cancellationToken);
        var ids = balances.Select(row => row.StockCardId).ToList();
        var cards = await _context.StockCards.AsNoTracking()
            .Where(card => card.CompanyId == companyId && card.IsActive && ids.Contains(card.Id))
            .OrderBy(card => card.Code)
            .ToListAsync(cancellationToken);
        var onHand = balances.ToDictionary(row => row.StockCardId, row => row.OnHand);
        return cards.Select(card => new CampaignHelperProductDto
        {
            StockCardId = card.Id,
            Code = card.Code,
            Name = card.Name,
            OnHand = onHand.GetValueOrDefault(card.Id)
        }).ToList();
    }
}

public class GetNewArrivalProductsQueryHandler : IRequestHandler<GetNewArrivalProductsQuery, IReadOnlyList<CampaignHelperProductDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _time;

    public GetNewArrivalProductsQueryHandler(IApplicationDbContext context, TimeProvider time)
    {
        _context = context;
        _time = time;
    }

    public async Task<IReadOnlyList<CampaignHelperProductDto>> Handle(GetNewArrivalProductsQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var since = _time.GetUtcNow().AddDays(-Math.Max(1, request.Days));
        var cards = await _context.StockCards.AsNoTracking()
            .Where(card => card.CompanyId == companyId && card.IsActive && card.Created >= since)
            .ToListAsync(cancellationToken);
        cards = cards.OrderByDescending(card => card.Created).ToList();
        var ids = cards.Select(card => card.Id).ToList();
        var onHand = await CampaignCatalog.OnHandByCardAsync(_context, companyId, ids, cancellationToken);
        return cards.Select(card => new CampaignHelperProductDto
        {
            StockCardId = card.Id,
            Code = card.Code,
            Name = card.Name,
            OnHand = onHand.GetValueOrDefault(card.Id)
        }).ToList();
    }
}
