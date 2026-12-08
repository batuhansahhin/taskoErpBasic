using Tasko.Application.Common.Interfaces;
using Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;
using Tasko.Application.Sales.Storefront.Commands.ApplyStorefrontCoupon;
using Tasko.Application.Sales.Storefront.Commands.CancelStorefrontAccountOrder;
using Tasko.Application.Sales.Storefront.Commands.CancelStorefrontOrder;
using Tasko.Application.Sales.Storefront.Commands.CheckoutStorefront;
using Tasko.Application.Sales.Storefront.Commands.CompleteCardPayment;
using Tasko.Application.Sales.Storefront.Commands.DeleteStorefrontCustomerAddress;
using Tasko.Application.Sales.Storefront.Commands.LoginStorefrontCustomer;
using Tasko.Application.Sales.Storefront.Commands.RegisterStorefrontCustomer;
using Tasko.Application.Sales.Storefront.Commands.RequestStorefrontReturn;
using Tasko.Application.Sales.Storefront.Commands.SaveStorefrontCustomerAddress;
using Tasko.Application.Sales.Storefront.Commands.StorefrontFavorites;
using Tasko.Application.Sales.Storefront.Commands.UpdateStorefrontAccountProfile;
using Tasko.Application.Sales.Storefront.Queries.GetStorefrontAccountOrders;
using Tasko.Application.Sales.Storefront.Queries.GetStorefrontAccountProfile;
using Tasko.Application.Sales.Storefront.Queries.GetStorefrontAppearance;
using Tasko.Application.Sales.Storefront.Queries.GetStorefrontCatalog;
using Tasko.Application.Sales.Storefront.Queries.GetStorefrontCustomerAddresses;
using Tasko.Application.Sales.Storefront.Queries.GetStorefrontShipping;
using Tasko.Application.Sales.Storefront.Queries.TrackStorefrontOrder;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class Storefront : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.AllowAnonymous();
        groupBuilder.MapGet(GetStorefrontCategories, "categories");
        groupBuilder.MapGet(GetStorefrontProducts, "products");
        groupBuilder.MapGet(GetStorefrontProduct, "products/{slug}");
        groupBuilder.MapGet(GetStorefrontShipping, "shipping");
        groupBuilder.MapGet(GetStorefrontAppearance, "appearance");
        groupBuilder.MapPost(ApplyStorefrontCoupon, "apply-coupon");
        groupBuilder.MapPost(CheckoutStorefront, "checkout");
        groupBuilder.MapPost(CompleteCardPayment, "payments/complete");
        groupBuilder.MapPost(TrackStorefrontOrder, "track-order");
        groupBuilder.MapPost(CancelStorefrontOrder, "cancel-order");

        groupBuilder.MapPost(RegisterStorefrontCustomer, "auth/register");
        groupBuilder.MapPost(LoginStorefrontCustomer, "auth/login");
        groupBuilder.MapGet(GetStorefrontAccountProfile, "account/profile");
        groupBuilder.MapPut(UpdateStorefrontAccountProfile, "account/profile");
        groupBuilder.MapGet(GetStorefrontCustomerAddresses, "account/addresses");
        groupBuilder.MapPost(CreateStorefrontCustomerAddress, "account/addresses");
        groupBuilder.MapPut(UpdateStorefrontCustomerAddress, "account/addresses/{id:int}");
        groupBuilder.MapDelete(DeleteStorefrontCustomerAddress, "account/addresses/{id:int}");
        groupBuilder.MapGet(GetStorefrontAccountOrders, "account/orders");
        groupBuilder.MapPost(CancelStorefrontAccountOrder, "account/orders/{id:int}/cancel");
        groupBuilder.MapPost(RequestStorefrontReturn, "account/orders/{id:int}/return");
        groupBuilder.MapGet(GetStorefrontFavorites, "account/favorites");
        groupBuilder.MapPost(AddStorefrontFavorite, "account/favorites");
        groupBuilder.MapDelete(RemoveStorefrontFavorite, "account/favorites/{slug}");
        groupBuilder.MapPost(MergeStorefrontFavorites, "account/favorites/merge");
    }

    public static async Task<Ok<IReadOnlyList<StorefrontCategoryDto>>> GetStorefrontCategories(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetStorefrontCategoriesQuery()));
    }

    public static async Task<Ok<IReadOnlyList<StorefrontProductDto>>> GetStorefrontProducts(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetStorefrontProductsQuery()));
    }

    public static async Task<Ok<StorefrontProductDetailDto>> GetStorefrontProduct(ISender sender, string slug)
    {
        return TypedResults.Ok(await sender.Send(new GetStorefrontProductQuery(slug)));
    }

    public static async Task<Ok<StorefrontAppearanceDto>> GetStorefrontAppearance(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetStorefrontAppearanceQuery()));
    }

    public static async Task<Ok<StorefrontShippingDto>> GetStorefrontShipping(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetStorefrontShippingQuery()));
    }

    public static async Task<Ok<StorefrontCouponQuoteDto>> ApplyStorefrontCoupon(ISender sender, ApplyStorefrontCouponCommand command)
    {
        return TypedResults.Ok(await sender.Send(command));
    }

    public static async Task<Results<Created<MarketplaceOrderResultDto>, UnauthorizedHttpResult>> CheckoutStorefront(
        ISender sender,
        CheckoutStorefrontCommand command,
        HttpRequest request,
        IStorefrontCustomerSession session)
    {
        var customerId = TryCustomer(request, session);
        var created = await sender.Send(command with { StorefrontCustomerId = customerId });
        return TypedResults.Created($"/api/storefront/orders/{created.Id}", created);
    }

    public static async Task<Ok<CompleteCardPaymentResult>> CompleteCardPayment(ISender sender, CompleteCardPaymentCommand command)
    {
        return TypedResults.Ok(await sender.Send(command));
    }

    public static async Task<Ok<StorefrontOrderTrackingDto>> TrackStorefrontOrder(ISender sender, TrackStorefrontOrderQuery query)
    {
        return TypedResults.Ok(await sender.Send(query));
    }

    public static async Task<Ok<StorefrontOrderTrackingDto>> CancelStorefrontOrder(ISender sender, CancelStorefrontOrderCommand command)
    {
        return TypedResults.Ok(await sender.Send(command));
    }

    public static async Task<Ok<StorefrontAuthDto>> RegisterStorefrontCustomer(ISender sender, RegisterStorefrontCustomerCommand command)
    {
        return TypedResults.Ok(await sender.Send(command));
    }

    public static async Task<Ok<StorefrontAuthDto>> LoginStorefrontCustomer(ISender sender, LoginStorefrontCustomerCommand command)
    {
        return TypedResults.Ok(await sender.Send(command));
    }

    public static async Task<Results<Ok<StorefrontAccountProfileDto>, UnauthorizedHttpResult>> GetStorefrontAccountProfile(
        ISender sender,
        HttpRequest request,
        IStorefrontCustomerSession session)
    {
        if (!TryCustomer(request, session, out var customerId))
        {
            return TypedResults.Unauthorized();
        }

        return TypedResults.Ok(await sender.Send(new GetStorefrontAccountProfileQuery(customerId)));
    }

    public static async Task<Results<Ok<StorefrontAccountProfileDto>, UnauthorizedHttpResult>> UpdateStorefrontAccountProfile(
        ISender sender,
        UpdateStorefrontAccountProfileCommand command,
        HttpRequest request,
        IStorefrontCustomerSession session)
    {
        if (!TryCustomer(request, session, out var customerId))
        {
            return TypedResults.Unauthorized();
        }

        return TypedResults.Ok(await sender.Send(command with { CustomerId = customerId }));
    }

    public static async Task<Results<Ok<IReadOnlyList<StorefrontCustomerAddressDto>>, UnauthorizedHttpResult>> GetStorefrontCustomerAddresses(
        ISender sender,
        HttpRequest request,
        IStorefrontCustomerSession session)
    {
        if (!TryCustomer(request, session, out var customerId))
        {
            return TypedResults.Unauthorized();
        }

        return TypedResults.Ok(await sender.Send(new GetStorefrontCustomerAddressesQuery(customerId)));
    }

    public static async Task<Results<Created<StorefrontCustomerAddressDto>, UnauthorizedHttpResult>> CreateStorefrontCustomerAddress(
        ISender sender,
        SaveStorefrontCustomerAddressCommand command,
        HttpRequest request,
        IStorefrontCustomerSession session)
    {
        if (!TryCustomer(request, session, out var customerId))
        {
            return TypedResults.Unauthorized();
        }

        var created = await sender.Send(command with { CustomerId = customerId, AddressId = null });
        return TypedResults.Created($"/api/storefront/account/addresses/{created.Id}", created);
    }

    public static async Task<Results<Ok<StorefrontCustomerAddressDto>, UnauthorizedHttpResult>> UpdateStorefrontCustomerAddress(
        ISender sender,
        int id,
        SaveStorefrontCustomerAddressCommand command,
        HttpRequest request,
        IStorefrontCustomerSession session)
    {
        if (!TryCustomer(request, session, out var customerId))
        {
            return TypedResults.Unauthorized();
        }

        return TypedResults.Ok(await sender.Send(command with { CustomerId = customerId, AddressId = id }));
    }

    public static async Task<Results<NoContent, UnauthorizedHttpResult>> DeleteStorefrontCustomerAddress(
        ISender sender,
        int id,
        HttpRequest request,
        IStorefrontCustomerSession session)
    {
        if (!TryCustomer(request, session, out var customerId))
        {
            return TypedResults.Unauthorized();
        }

        await sender.Send(new DeleteStorefrontCustomerAddressCommand(customerId, id));
        return TypedResults.NoContent();
    }

    public static async Task<Results<Ok<IReadOnlyList<StorefrontAccountOrderDto>>, UnauthorizedHttpResult>> GetStorefrontAccountOrders(
        ISender sender,
        HttpRequest request,
        IStorefrontCustomerSession session)
    {
        if (!TryCustomer(request, session, out var customerId))
        {
            return TypedResults.Unauthorized();
        }

        return TypedResults.Ok(await sender.Send(new GetStorefrontAccountOrdersQuery(customerId)));
    }

    public static async Task<Results<Ok<StorefrontAccountOrderDto>, UnauthorizedHttpResult>> CancelStorefrontAccountOrder(
        ISender sender,
        int id,
        HttpRequest request,
        IStorefrontCustomerSession session)
    {
        if (!TryCustomer(request, session, out var customerId))
        {
            return TypedResults.Unauthorized();
        }

        return TypedResults.Ok(await sender.Send(new CancelStorefrontAccountOrderCommand(customerId, id)));
    }

    public static async Task<Results<Ok<StorefrontAccountOrderDto>, UnauthorizedHttpResult>> RequestStorefrontReturn(
        ISender sender,
        int id,
        RequestStorefrontReturnBody body,
        HttpRequest request,
        IStorefrontCustomerSession session)
    {
        if (!TryCustomer(request, session, out var customerId))
        {
            return TypedResults.Unauthorized();
        }

        return TypedResults.Ok(await sender.Send(new RequestStorefrontReturnCommand
        {
            CustomerId = customerId,
            OrderId = id,
            Note = body.Note
        }));
    }

    public static async Task<Results<Ok<IReadOnlyList<StorefrontProductDto>>, UnauthorizedHttpResult>> GetStorefrontFavorites(
        ISender sender,
        HttpRequest request,
        IStorefrontCustomerSession session)
    {
        if (!TryCustomer(request, session, out var customerId))
        {
            return TypedResults.Unauthorized();
        }

        return TypedResults.Ok(await sender.Send(new GetStorefrontFavoritesQuery(customerId)));
    }

    public static async Task<Results<Ok<IReadOnlyList<StorefrontProductDto>>, UnauthorizedHttpResult>> AddStorefrontFavorite(
        ISender sender,
        AddStorefrontFavoriteBody body,
        HttpRequest request,
        IStorefrontCustomerSession session)
    {
        if (!TryCustomer(request, session, out var customerId))
        {
            return TypedResults.Unauthorized();
        }

        return TypedResults.Ok(await sender.Send(new AddStorefrontFavoriteCommand(customerId, body.Slug ?? string.Empty)));
    }

    public static async Task<Results<Ok<IReadOnlyList<StorefrontProductDto>>, UnauthorizedHttpResult>> RemoveStorefrontFavorite(
        ISender sender,
        string slug,
        HttpRequest request,
        IStorefrontCustomerSession session)
    {
        if (!TryCustomer(request, session, out var customerId))
        {
            return TypedResults.Unauthorized();
        }

        return TypedResults.Ok(await sender.Send(new RemoveStorefrontFavoriteCommand(customerId, slug)));
    }

    public static async Task<Results<Ok<IReadOnlyList<StorefrontProductDto>>, UnauthorizedHttpResult>> MergeStorefrontFavorites(
        ISender sender,
        MergeStorefrontFavoritesBody body,
        HttpRequest request,
        IStorefrontCustomerSession session)
    {
        if (!TryCustomer(request, session, out var customerId))
        {
            return TypedResults.Unauthorized();
        }

        return TypedResults.Ok(await sender.Send(new MergeStorefrontFavoritesCommand
        {
            CustomerId = customerId,
            Slugs = body.Slugs ?? []
        }));
    }

    public record AddStorefrontFavoriteBody(string? Slug);

    public record MergeStorefrontFavoritesBody(List<string>? Slugs);

    public record RequestStorefrontReturnBody(string? Note);

    private static int? TryCustomer(HttpRequest request, IStorefrontCustomerSession session)
        => TryCustomer(request, session, out var customerId) ? customerId : null;

    private static bool TryCustomer(HttpRequest request, IStorefrontCustomerSession session, out int customerId)
    {
        customerId = 0;
        var header = request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";
        if (!header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return session.TryRead(header[prefix.Length..].Trim(), out customerId);
    }
}
