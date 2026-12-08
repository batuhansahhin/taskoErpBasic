using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Inventory.StockCards.Queries.GetSalesPlaces;

[Authorize(Roles = RoleSets.InventoryRead)]
public record GetSalesPlacesQuery(int StockCardId) : IRequest<IReadOnlyList<StockSalesPlaceDto>>;

public class GetSalesPlacesQueryHandler : IRequestHandler<GetSalesPlacesQuery, IReadOnlyList<StockSalesPlaceDto>>
{
    private readonly IApplicationDbContext _context;

    public GetSalesPlacesQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<StockSalesPlaceDto>> Handle(GetSalesPlacesQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var card = await _context.StockCards.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == request.StockCardId && item.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.StockCardId, card);

        return await _context.StockSalesPlaces
            .AsNoTracking()
            .Where(place => place.StockCardId == request.StockCardId)
            .OrderBy(place => place.Customer.Code)
            .Select(place => new StockSalesPlaceDto
            {
                Id = place.Id,
                CustomerId = place.CustomerId,
                CustomerCode = place.Customer.Code,
                CustomerName = place.Customer.Name,
                CustomerStockCode = place.CustomerStockCode
            })
            .ToListAsync(cancellationToken);
    }
}
