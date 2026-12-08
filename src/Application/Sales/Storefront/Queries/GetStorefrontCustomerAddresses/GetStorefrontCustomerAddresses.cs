using Tasko.Application.Common.Security;
using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Sales.Storefront.Commands.SaveStorefrontCustomerAddress;

namespace Tasko.Application.Sales.Storefront.Queries.GetStorefrontCustomerAddresses;

[PortalAuthorize(PortalAudience.StorefrontCustomer)]
public record GetStorefrontCustomerAddressesQuery : IRequest<IReadOnlyList<StorefrontCustomerAddressDto>>;

public class GetStorefrontCustomerAddressesQueryHandler : IRequestHandler<GetStorefrontCustomerAddressesQuery, IReadOnlyList<StorefrontCustomerAddressDto>>
{
    private readonly IPortalUser _portal;
    private readonly IApplicationDbContext _context;

    public GetStorefrontCustomerAddressesQueryHandler(IApplicationDbContext context, IPortalUser portal)
    {
        _portal = portal;
        _context = context;
    }

    public async Task<IReadOnlyList<StorefrontCustomerAddressDto>> Handle(GetStorefrontCustomerAddressesQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var customer = await _context.StorefrontCustomers.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == _portal.StorefrontCustomerId && item.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(_portal.StorefrontCustomerId, customer);

        var rows = await _context.StorefrontCustomerAddresses.AsNoTracking()
            .Where(item => item.CustomerId == _portal.StorefrontCustomerId)
            .OrderByDescending(item => item.IsDefault)
            .ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);

        return rows.Select(SaveStorefrontCustomerAddressCommandHandler.Map).ToList();
    }
}
