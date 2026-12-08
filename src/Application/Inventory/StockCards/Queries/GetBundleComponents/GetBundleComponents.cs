using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Inventory.StockCards.Queries.GetBundleComponents;

[Authorize(Roles = RoleSets.InventoryRead)]
public record GetBundleComponentsQuery(int StockCardId) : IRequest<IReadOnlyList<BundleComponentDto>>;

public class BundleComponentDto
{
    public int StockCardId { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public decimal Quantity { get; init; }
}

public class GetBundleComponentsQueryHandler : IRequestHandler<GetBundleComponentsQuery, IReadOnlyList<BundleComponentDto>>
{
    private readonly IApplicationDbContext _context;

    public GetBundleComponentsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<BundleComponentDto>> Handle(GetBundleComponentsQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var card = await _context.StockCards.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == request.StockCardId && item.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.StockCardId, card);

        return await _context.ProductBundleItems
            .AsNoTracking()
            .Where(item => item.BundleStockCardId == card.Id)
            .OrderBy(item => item.Id)
            .Select(item => new BundleComponentDto
            {
                StockCardId = item.ComponentStockCardId,
                Code = item.Component.Code,
                Name = item.Component.Name,
                Quantity = item.Quantity
            })
            .ToListAsync(cancellationToken);
    }
}
