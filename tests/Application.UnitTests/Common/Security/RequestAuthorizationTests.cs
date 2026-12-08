using System.Reflection;
using MediatR;
using NUnit.Framework;
using Shouldly;
using Tasko.Application.Common.Security;
using Tasko.Domain.Constants;

namespace Tasko.Application.UnitTests.Common.Security;

/// <summary>
/// Mimari kural: her request ya panel rol kümesi (<c>[Authorize(Roles=...)]</c>), ya portal oturumu
/// (<c>[PortalAuthorize]</c>) taşır, ya da aşağıdaki açık anonim listede yer alır. Rolsüz <c>[Authorize]</c> yasaktır.
/// </summary>
public class RequestAuthorizationTests
{
    /// <summary>Kimlik gerektirmeyen portal ve entegrasyon request'leri (Sprint 1.5).</summary>
    private static readonly HashSet<string> AnonymousRequests =
    [
        // B2B bayi girişi
        "LoginB2BCommand",
        // B2C vitrin: giriş/kayıt, katalog okuma, kupon, misafir checkout, takip, ödeme dönüşü
        "LoginStorefrontCustomerCommand", "RegisterStorefrontCustomerCommand",
        "GetStorefrontAppearanceQuery", "GetStorefrontCategoriesQuery", "GetStorefrontProductQuery",
        "GetStorefrontProductsQuery", "GetStorefrontShippingQuery", "ApplyStorefrontCouponCommand",
        "CheckoutStorefrontCommand", "CompleteCardPaymentCommand", "TrackStorefrontOrderQuery",
        "CancelStorefrontOrderCommand",
        // B2C entegrasyonu (X-B2C-Api-Key uçta doğrulanır)
        "SyncB2CProductsExternalCommand", "GetB2CIntegrationSchemaInfoQuery",
    ];

    /// <summary>Hangi portal kitlesine ait olduğu sabitlenen request'ler; yanlış kitleye kayma testte yakalanır.</summary>
    private static readonly Dictionary<string, PortalAudience> PortalRequests = new()
    {
        ["GetB2BAccountQuery"] = PortalAudience.Dealer,
        ["GetB2BCatalogQuery"] = PortalAudience.Dealer,
        ["PlaceB2BOrderCommand"] = PortalAudience.Dealer,
        ["GetStorefrontAccountProfileQuery"] = PortalAudience.StorefrontCustomer,
        ["UpdateStorefrontAccountProfileCommand"] = PortalAudience.StorefrontCustomer,
        ["GetStorefrontCustomerAddressesQuery"] = PortalAudience.StorefrontCustomer,
        ["SaveStorefrontCustomerAddressCommand"] = PortalAudience.StorefrontCustomer,
        ["DeleteStorefrontCustomerAddressCommand"] = PortalAudience.StorefrontCustomer,
        ["GetStorefrontAccountOrdersQuery"] = PortalAudience.StorefrontCustomer,
        ["CancelStorefrontAccountOrderCommand"] = PortalAudience.StorefrontCustomer,
        ["RequestStorefrontReturnCommand"] = PortalAudience.StorefrontCustomer,
        ["GetStorefrontFavoritesQuery"] = PortalAudience.StorefrontCustomer,
        ["AddStorefrontFavoriteCommand"] = PortalAudience.StorefrontCustomer,
        ["RemoveStorefrontFavoriteCommand"] = PortalAudience.StorefrontCustomer,
        ["MergeStorefrontFavoritesCommand"] = PortalAudience.StorefrontCustomer,
    };

    private static IEnumerable<Type> RequestTypes() =>
        typeof(RoleSets).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IBaseRequest).IsAssignableFrom(type));

    [Test]
    public void EveryRequestIsRoleGuardedPortalGuardedOrExplicitlyAnonymous()
    {
        var offenders = RequestTypes()
            .Where(type => !AnonymousRequests.Contains(type.Name))
            .Where(type => type.GetCustomAttribute<PortalAuthorizeAttribute>() is null)
            .Where(type =>
            {
                var attributes = type.GetCustomAttributes<AuthorizeAttribute>().ToList();
                return attributes.Count == 0 || attributes.Any(attribute => string.IsNullOrWhiteSpace(attribute.Roles));
            })
            .Select(type => type.FullName)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void PortalRequestsDeclareExpectedAudienceAndNoPanelRoles()
    {
        var types = RequestTypes().ToDictionary(type => type.Name);
        foreach (var (name, audience) in PortalRequests)
        {
            types.ShouldContainKey(name);
            var type = types[name];
            type.GetCustomAttribute<PortalAuthorizeAttribute>().ShouldNotBeNull(name).Audience.ShouldBe(audience, name);
            type.GetCustomAttributes<AuthorizeAttribute>().ShouldBeEmpty(name);
            type.GetProperty("CustomerId").ShouldBeNull($"{name} müşteri kimliğini istekten değil IPortalUser'dan almalı.");
        }

        RequestTypes()
            .Where(type => type.GetCustomAttribute<PortalAuthorizeAttribute>() is not null)
            .Select(type => type.Name)
            .Where(name => !PortalRequests.ContainsKey(name))
            .ShouldBeEmpty();
    }

    [Test]
    public void AnonymousAllowListHasNoStaleOrGuardedEntries()
    {
        var types = RequestTypes().ToDictionary(type => type.Name);
        AnonymousRequests.Where(name => !types.ContainsKey(name)).ShouldBeEmpty();
        AnonymousRequests
            .Where(name => types.TryGetValue(name, out var type)
                && (type.GetCustomAttribute<PortalAuthorizeAttribute>() is not null || type.GetCustomAttributes<AuthorizeAttribute>().Any()))
            .ShouldBeEmpty();
    }

    [Test]
    public void RoleSetsOnlyContainKnownRoles()
    {
        foreach (var (name, roles) in AuthorizationPolicies.RoleSetPolicies())
        {
            roles.ShouldNotBeEmpty(name);
            roles.ShouldAllBe(role => Roles.All.Contains(role), name);
        }
    }
}
