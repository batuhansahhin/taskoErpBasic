using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Sales.Storefront.Commands.SaveStorefrontCustomerAddress;

namespace Tasko.Application.Sales.Storefront.Queries.GetStorefrontCustomerAddresses;

public record GetStorefrontCustomerAddressesQuery(int CustomerId) : IRequest<IReadOnlyList<StorefrontCustomerAddressDto>>;

public class GetStorefrontCustomerAddressesQueryHandler : IRequestHandler<GetStorefrontCustomerAddressesQuery, IReadOnlyList<StorefrontCustomerAddressDto>>
{
    private readonly IApplicationDbContext _context;

    public GetStorefrontCustomerAddressesQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<StorefrontCustomerAddressDto>> Handle(GetStorefrontCustomerAddressesQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var customer = await _context.StorefrontCustomers.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == request.CustomerId && item.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.CustomerId, customer);

        var rows = await _context.StorefrontCustomerAddresses.AsNoTracking()
            .Where(item => item.CustomerId == request.CustomerId)
            .OrderByDescending(item => item.IsDefault)
            .ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);

        return rows.Select(SaveStorefrontCustomerAddressCommandHandler.Map).ToList();
    }
}
