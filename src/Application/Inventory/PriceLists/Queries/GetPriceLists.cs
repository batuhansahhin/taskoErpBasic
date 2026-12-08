using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;

namespace Tasko.Application.Inventory.PriceLists.Queries;

[Authorize(Roles = "Administrator,StockClerk,Finance")]
public record GetPriceListsQuery(PriceKind? Kind = null) : IRequest<IReadOnlyList<PriceListSummaryDto>>;

public class GetPriceListsQueryHandler : IRequestHandler<GetPriceListsQuery, IReadOnlyList<PriceListSummaryDto>>
{
    private readonly IApplicationDbContext _context;

    public GetPriceListsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<PriceListSummaryDto>> Handle(GetPriceListsQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);

        var query = _context.PriceLists
            .AsNoTracking()
            .Where(p => p.CompanyId == companyId);

        if (request.Kind.HasValue)
        {
            query = query.Where(p => p.Kind == request.Kind.Value);
        }

        return await query
            .OrderBy(p => p.Code)
            .Select(p => new PriceListSummaryDto(
                p.Id,
                p.Code,
                p.Name,
                p.Kind,
                p.CurrencyCode,
                p.ValidFrom,
                p.ValidTo,
                p.IsActive,
                p.Items.Count,
                p.Description))
            .ToListAsync(cancellationToken);
    }
}
