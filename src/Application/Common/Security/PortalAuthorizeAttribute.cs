namespace Tasko.Application.Common.Security;

public enum PortalAudience
{
    StorefrontCustomer = 2,
}

/// <summary>
/// Request'in yalnızca geçerli portal oturumuyla çalışacağını belirtir.
/// <see cref="Behaviours.PortalAuthorizationBehaviour{TRequest, TResponse}"/> token'ı ve müşterinin DB'deki durumunu doğrular.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
public sealed class PortalAuthorizeAttribute : Attribute
{
    public PortalAuthorizeAttribute(PortalAudience audience) => Audience = audience;

    public PortalAudience Audience { get; }
}
