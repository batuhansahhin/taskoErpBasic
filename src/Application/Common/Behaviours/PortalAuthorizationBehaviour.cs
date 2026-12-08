using System.Reflection;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Common.Behaviours;

/// <summary>
/// <see cref="PortalAuthorizeAttribute"/> taşıyan request'lerde portal oturumunu doğrular.
/// Token tek başına yetmez: bayi hâlâ aktif ve bayi olmalı, vitrin müşterisi hâlâ var olmalıdır.
/// </summary>
public class PortalAuthorizationBehaviour<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IPortalUser _portal;
    private readonly IApplicationDbContext _context;

    public PortalAuthorizationBehaviour(IPortalUser portal, IApplicationDbContext context)
    {
        _portal = portal;
        _context = context;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var attribute = request.GetType().GetCustomAttribute<PortalAuthorizeAttribute>();
        if (attribute is null)
        {
            return await next();
        }

        var allowed = attribute.Audience switch
        {
            PortalAudience.Dealer => _portal.DealerCustomerIdOrNull is int dealerId
                && await _context.Customers.AsNoTracking().AnyAsync(
                    item => item.Id == dealerId
                        && item.IsActive
                        && item.IsB2BDealer
                        && item.DealerPasswordHash != null,
                    cancellationToken),
            PortalAudience.StorefrontCustomer => _portal.StorefrontCustomerIdOrNull is int customerId
                && await _context.StorefrontCustomers.AsNoTracking().AnyAsync(item => item.Id == customerId, cancellationToken),
            _ => false,
        };

        if (!allowed)
        {
            throw new UnauthorizedAccessException();
        }

        return await next();
    }
}
