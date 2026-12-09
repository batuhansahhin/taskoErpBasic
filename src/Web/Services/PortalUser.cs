using Tasko.Application.Common.Interfaces;

namespace Tasko.Web.Services;

/// <summary>
/// Vitrin müşteri oturumunu <c>Authorization: Bearer</c> başlığından istek başına bir kez çözer.
/// </summary>
public sealed class PortalUser : IPortalUser
{
    private readonly Lazy<int?> _storefront;

    public PortalUser(IHttpContextAccessor accessor, IStorefrontCustomerSession customers)
    {
        var token = new Lazy<string?>(() => BearerToken(accessor.HttpContext));
        _storefront = new Lazy<int?>(() => token.Value is { } value && customers.TryRead(value, out var id) ? id : null);
    }

    public int? StorefrontCustomerIdOrNull => _storefront.Value;

    private static string? BearerToken(HttpContext? context)
    {
        var header = context?.Request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";
        if (string.IsNullOrEmpty(header) || !header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var token = header[prefix.Length..].Trim();
        return token.Length == 0 ? null : token;
    }
}
