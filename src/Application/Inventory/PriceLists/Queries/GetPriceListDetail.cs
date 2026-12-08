using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Inventory.PriceLists.Queries;

[Authorize(Roles = "Administrator,StockClerk,Finance")]
public record GetPriceListDetailQuery(int Id) : IRequest<PriceListDetailDto>;

public class GetPriceListDetailQueryHandler : IRequestHandler<GetPriceListDetailQuery, PriceListDetailDto>
{
    private readonly IApplicationDbContext _context;

    public GetPriceListDetailQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<PriceListDetailDto> Handle(GetPriceListDetailQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);

        var entity = await _context.PriceLists
            .AsNoTracking()
            .Include(p => p.Items)
            .ThenInclude(i => i.StockCard)
            .SingleOrDefaultAsync(p => p.Id == request.Id && p.CompanyId == companyId, cancellationToken);

        Guard.Against.NotFound(request.Id, entity);

        var items = entity.Items
            .OrderBy(i => i.StockCard.Code)
            .Select(i => new PriceListItemDto(
                i.Id,
                i.StockCardId,
                i.StockCard.Code,
                i.StockCard.Name,
                i.StockCard.UnitCode,
                i.UnitPrice,
                i.DiscountRate))
            .ToList();

        return new PriceListDetailDto(
            entity.Id,
            entity.Code,
            entity.Name,
            entity.Kind,
            entity.CurrencyCode,
            entity.ValidFrom,
            entity.ValidTo,
            entity.IsActive,
            entity.Description,
            items);
    }
}
