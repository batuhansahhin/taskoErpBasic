using System.Reflection;
using MediatR;
using NUnit.Framework;
using Shouldly;
using Tasko.Application.Common.Security;
using Tasko.Domain.Constants;

namespace Tasko.Application.UnitTests.Common.Security;

/// <summary>
/// Mimari kural: her ERP request'i rol kümesi taşır. Rolsüz <c>[Authorize]</c> yasaktır.
/// Yalnızca vitrin/bayi portalı ve API anahtarlı B2C entegrasyonu request'leri öznitelik taşımaz
/// (portal güvenliği Sprint 1.5'te pipeline'a taşınacak).
/// </summary>
public class RequestAuthorizationTests
{
    private static readonly HashSet<string> PortalRequests =
    [
        // B2B bayi portalı
        "LoginB2BCommand", "GetB2BAccountQuery", "GetB2BCatalogQuery", "PlaceB2BOrderCommand",
        // B2C vitrin ve müşteri hesabı
        "AddStorefrontFavoriteCommand", "RemoveStorefrontFavoriteCommand", "MergeStorefrontFavoritesCommand",
        "GetStorefrontFavoritesQuery", "ApplyStorefrontCouponCommand", "CancelStorefrontAccountOrderCommand",
        "CancelStorefrontOrderCommand", "CheckoutStorefrontCommand", "CompleteCardPaymentCommand",
        "DeleteStorefrontCustomerAddressCommand", "SaveStorefrontCustomerAddressCommand",
        "GetStorefrontCustomerAddressesQuery", "GetStorefrontAccountOrdersQuery", "GetStorefrontAccountProfileQuery",
        "UpdateStorefrontAccountProfileCommand", "GetStorefrontAppearanceQuery", "GetStorefrontCategoriesQuery",
        "GetStorefrontProductQuery", "GetStorefrontProductsQuery", "GetStorefrontShippingQuery",
        "LoginStorefrontCustomerCommand", "RegisterStorefrontCustomerCommand", "RequestStorefrontReturnCommand",
        "TrackStorefrontOrderQuery",
        // B2C entegrasyonu (X-B2C-Api-Key)
        "SyncB2CProductsExternalCommand", "GetB2CIntegrationSchemaInfoQuery",
    ];

    private static IEnumerable<Type> RequestTypes() =>
        typeof(RoleSets).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IBaseRequest).IsAssignableFrom(type));

    [Test]
    public void EveryErpRequestDeclaresRoles()
    {
        var offenders = RequestTypes()
            .Where(type => !PortalRequests.Contains(type.Name))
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
    public void PortalAllowListHasNoStaleEntries()
    {
        var names = RequestTypes().Select(type => type.Name).ToHashSet();
        PortalRequests.Where(name => !names.Contains(name)).ShouldBeEmpty();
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
