using System.Reflection;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Common.Behaviours;

/// <summary>
/// <see cref="PortalAuthorizeAttribute"/> taşıyan request'lerde portal oturumunu doğrular.
/// Token tek başına yetmez: vitrin müşterisi hâlâ var olmalıdır.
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
