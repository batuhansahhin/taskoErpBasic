using System.Security.Claims;
using Tasko.Application.Common.Logging;

namespace Tasko.Web.Services;

/// <summary>İşlem geçmişi bağlamı: istek kimliği (işlem gruplaması), kullanıcı, IP ve yol HTTP isteğinden okunur.</summary>
public sealed class HttpAuditContext : IAuditContext
{
    private readonly IHttpContextAccessor _accessor;

    public HttpAuditContext(IHttpContextAccessor accessor) => _accessor = accessor;

    public string? CorrelationId => _accessor.HttpContext?.TraceIdentifier;

    public string? ActorId => _accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);

    public string? ActorName => _accessor.HttpContext?.User.Identity?.IsAuthenticated == true
        ? _accessor.HttpContext.User.FindFirstValue(ClaimTypes.Email) ?? _accessor.HttpContext.User.Identity.Name
        : null;

    public string? IpAddress => _accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public string? RequestPath => _accessor.HttpContext?.Request.Path.Value;
}
