using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Sales.Storefront.Commands.CreateB2CCoupon;

namespace Tasko.Application.Sales.Storefront.Queries.GetB2CCoupons;

[Authorize(Roles = RoleSets.Channels)]
public record GetB2CCouponsQuery : IRequest<IReadOnlyList<B2CCouponDto>>;

public class GetB2CCouponsQueryHandler : IRequestHandler<GetB2CCouponsQuery, IReadOnlyList<B2CCouponDto>>
{
    private readonly IApplicationDbContext _context;

    public GetB2CCouponsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<B2CCouponDto>> Handle(GetB2CCouponsQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var rows = await _context.B2CCoupons.AsNoTracking()
            .Where(item => item.CompanyId == companyId)
            .OrderBy(item => item.Code)
            .ToListAsync(cancellationToken);
        return rows.Select(B2CCouponMap.From).ToList();
    }
}
