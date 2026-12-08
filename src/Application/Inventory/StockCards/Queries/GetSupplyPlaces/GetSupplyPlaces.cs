using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Inventory.StockCards.Queries.GetSupplyPlaces;

[Authorize(Roles = RoleSets.InventoryRead)]
public record GetSupplyPlacesQuery(int StockCardId) : IRequest<IReadOnlyList<StockSupplyPlaceDto>>;

public class GetSupplyPlacesQueryHandler : IRequestHandler<GetSupplyPlacesQuery, IReadOnlyList<StockSupplyPlaceDto>>
{
    private readonly IApplicationDbContext _context;

    public GetSupplyPlacesQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<StockSupplyPlaceDto>> Handle(GetSupplyPlacesQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var card = await _context.StockCards.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == request.StockCardId && item.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.StockCardId, card);

        return await _context.StockSupplyPlaces
            .AsNoTracking()
            .Where(place => place.StockCardId == request.StockCardId)
            .OrderBy(place => place.Supplier.Code)
            .Select(place => new StockSupplyPlaceDto
            {
                Id = place.Id,
                SupplierId = place.SupplierId,
                SupplierCode = place.Supplier.Code,
                SupplierName = place.Supplier.Name,
                SupplierStockCode = place.SupplierStockCode
            })
            .ToListAsync(cancellationToken);
    }
}
