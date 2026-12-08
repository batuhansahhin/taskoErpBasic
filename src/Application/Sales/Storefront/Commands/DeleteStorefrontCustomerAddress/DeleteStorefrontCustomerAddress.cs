using Tasko.Application.Common.Security;
using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;

namespace Tasko.Application.Sales.Storefront.Commands.DeleteStorefrontCustomerAddress;

[PortalAuthorize(PortalAudience.StorefrontCustomer)]
public record DeleteStorefrontCustomerAddressCommand(int AddressId) : IRequest;

public class DeleteStorefrontCustomerAddressCommandHandler : IRequestHandler<DeleteStorefrontCustomerAddressCommand>
{
    private readonly IPortalUser _portal;
    private readonly IApplicationDbContext _context;

    public DeleteStorefrontCustomerAddressCommandHandler(IApplicationDbContext context, IPortalUser portal)
    {
        _portal = portal;
        _context = context;
    }

    public async Task Handle(DeleteStorefrontCustomerAddressCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var customer = await _context.StorefrontCustomers
            .Include(item => item.Addresses)
            .SingleOrDefaultAsync(item => item.Id == _portal.StorefrontCustomerId && item.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(_portal.StorefrontCustomerId, customer);

        var address = customer.Addresses.SingleOrDefault(item => item.Id == request.AddressId);
        Guard.Against.NotFound(request.AddressId, address);

        var wasDefault = address.IsDefault;
        _context.StorefrontCustomerAddresses.Remove(address);
        customer.Addresses.Remove(address);
        if (wasDefault)
        {
            var next = customer.Addresses.OrderBy(item => item.Id).FirstOrDefault();
            if (next is not null)
            {
                next.IsDefault = true;
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
    }
}
