using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Sales.Marketplace.Queries.GetMarketplaceSyncQueue;

[Authorize(Roles = RoleSets.Channels)]
public record GetMarketplaceSyncQueueQuery : IRequest<IReadOnlyList<MarketplaceSyncQueueItemDto>>;

public class MarketplaceSyncQueueItemDto
{
    public int Id { get; init; }

    public int StockCardId { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public decimal Quantity { get; init; }

    public string Status { get; init; } = string.Empty;
}

public class GetMarketplaceSyncQueueQueryHandler : IRequestHandler<GetMarketplaceSyncQueueQuery, IReadOnlyList<MarketplaceSyncQueueItemDto>>
{
    private readonly IApplicationDbContext _context;

    public GetMarketplaceSyncQueueQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<MarketplaceSyncQueueItemDto>> Handle(GetMarketplaceSyncQueueQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        return await (
            from sync in _context.MarketplaceStockSyncs.AsNoTracking()
            join card in _context.StockCards.AsNoTracking() on sync.StockCardId equals card.Id
            where sync.CompanyId == companyId
            orderby sync.Id descending
            select new MarketplaceSyncQueueItemDto
            {
                Id = sync.Id,
                StockCardId = card.Id,
                Code = card.Code,
                Name = card.Name,
                Quantity = sync.Quantity,
                Status = sync.Status
            })
            .Take(50)
            .ToListAsync(cancellationToken);
    }
}
