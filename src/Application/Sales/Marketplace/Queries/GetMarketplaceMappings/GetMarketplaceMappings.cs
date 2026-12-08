using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.Marketplace.Queries.GetMarketplaceMappings;

[Authorize(Roles = RoleSets.Channels)]
public record GetMarketplaceMappingsQuery : IRequest<IReadOnlyList<MarketplaceMappingDto>>;

public class MarketplaceMappingDto
{
    public int Id { get; init; }

    public int StockCardId { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string? Barcode { get; init; }

    public bool IsBundle { get; init; }

    public SalesChannel Channel { get; init; }

    public string? ExternalSku { get; init; }

    public string ExternalBarcode { get; init; } = string.Empty;

    public decimal LastSyncedQuantity { get; init; }

    public DateTimeOffset? LastSyncAt { get; init; }

    public MarketplaceSyncStatus SyncStatus { get; init; }
}

public class GetMarketplaceMappingsQueryHandler : IRequestHandler<GetMarketplaceMappingsQuery, IReadOnlyList<MarketplaceMappingDto>>
{
    private readonly IApplicationDbContext _context;

    public GetMarketplaceMappingsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<MarketplaceMappingDto>> Handle(GetMarketplaceMappingsQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        return await (
            from mapping in _context.MarketplaceProductMappings.AsNoTracking()
            join card in _context.StockCards.AsNoTracking() on mapping.StockCardId equals card.Id
            where mapping.CompanyId == companyId
            orderby card.Code, mapping.Channel
            select new MarketplaceMappingDto
            {
                Id = mapping.Id,
                StockCardId = card.Id,
                Code = card.Code,
                Name = card.Name,
                Barcode = card.Barcode,
                IsBundle = card.IsBundle,
                Channel = mapping.Channel,
                ExternalSku = mapping.ExternalSku,
                ExternalBarcode = mapping.ExternalBarcode,
                LastSyncedQuantity = mapping.LastSyncedQuantity,
                LastSyncAt = mapping.LastSyncAt,
                SyncStatus = mapping.SyncStatus
            }).ToListAsync(cancellationToken);
    }
}
