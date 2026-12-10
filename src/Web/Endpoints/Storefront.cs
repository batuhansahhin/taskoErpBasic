using Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;
using Tasko.Application.Sales.Storefront.Commands.ApplyStorefrontCoupon;
using Tasko.Application.Sales.Storefront.Commands.CancelStorefrontAccountOrder;
using Tasko.Application.Sales.Storefront.Commands.CancelStorefrontOrder;
using Tasko.Application.Sales.Storefront.Commands.CheckoutStorefront;
using Tasko.Application.Sales.Storefront.Commands.CompleteCardPayment;
using Tasko.Application.Sales.Storefront.Commands.ReceiveCardPaymentNotification;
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
        groupBuilder.MapPost(PayTrNotification, "payments/paytr-notification");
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

    public static async Task<Created<MarketplaceOrderResultDto>> CheckoutStorefront(ISender sender, HttpContext http, CheckoutStorefrontCommand command)
    {
        var created = await sender.Send(command with { ClientIp = http.Connection.RemoteIpAddress?.ToString() });
        return TypedResults.Created($"/api/storefront/orders/{created.Id}", created);
    }

    public static async Task<Ok<CompleteCardPaymentResult>> CompleteCardPayment(ISender sender, CompleteCardPaymentCommand command)
    {
        return TypedResults.Ok(await sender.Send(command));
    }

    /// <summary>PayTR bildirim URL'si: form POST, imza doğrulanır, yanıt düz metin <c>OK</c>.</summary>
    public static async Task<Results<ContentHttpResult, BadRequest>> PayTrNotification(ISender sender, HttpRequest request)
    {
        if (!request.HasFormContentType)
        {
            return TypedResults.BadRequest();
        }

        var form = await request.ReadFormAsync();
        var fields = form.ToDictionary(field => field.Key, field => field.Value.ToString(), StringComparer.Ordinal);
        await sender.Send(new ReceiveCardPaymentNotificationCommand(fields));
        return TypedResults.Text("OK", "text/plain");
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

    // Hesap uçlarında müşteri kimliği Application katmanında [PortalAuthorize(StorefrontCustomer)] ile doğrulanır.
    public static async Task<Ok<StorefrontAccountProfileDto>> GetStorefrontAccountProfile(ISender sender)
        => TypedResults.Ok(await sender.Send(new GetStorefrontAccountProfileQuery()));

    public static async Task<Ok<StorefrontAccountProfileDto>> UpdateStorefrontAccountProfile(
        ISender sender,
        UpdateStorefrontAccountProfileCommand command)
        => TypedResults.Ok(await sender.Send(command));

    public static async Task<Ok<IReadOnlyList<StorefrontCustomerAddressDto>>> GetStorefrontCustomerAddresses(ISender sender)
        => TypedResults.Ok(await sender.Send(new GetStorefrontCustomerAddressesQuery()));

    public static async Task<Created<StorefrontCustomerAddressDto>> CreateStorefrontCustomerAddress(
        ISender sender,
        SaveStorefrontCustomerAddressCommand command)
    {
        var created = await sender.Send(command with { AddressId = null });
        return TypedResults.Created($"/api/storefront/account/addresses/{created.Id}", created);
    }

    public static async Task<Ok<StorefrontCustomerAddressDto>> UpdateStorefrontCustomerAddress(
        ISender sender,
        int id,
        SaveStorefrontCustomerAddressCommand command)
        => TypedResults.Ok(await sender.Send(command with { AddressId = id }));

    public static async Task<NoContent> DeleteStorefrontCustomerAddress(ISender sender, int id)
    {
        await sender.Send(new DeleteStorefrontCustomerAddressCommand(id));
        return TypedResults.NoContent();
    }

    public static async Task<Ok<IReadOnlyList<StorefrontAccountOrderDto>>> GetStorefrontAccountOrders(ISender sender)
        => TypedResults.Ok(await sender.Send(new GetStorefrontAccountOrdersQuery()));

    public static async Task<Ok<StorefrontAccountOrderDto>> CancelStorefrontAccountOrder(ISender sender, int id)
        => TypedResults.Ok(await sender.Send(new CancelStorefrontAccountOrderCommand(id)));

    public static async Task<Ok<StorefrontAccountOrderDto>> RequestStorefrontReturn(
        ISender sender,
        int id,
        RequestStorefrontReturnBody body)
        => TypedResults.Ok(await sender.Send(new RequestStorefrontReturnCommand { OrderId = id, Note = body.Note }));

    public static async Task<Ok<IReadOnlyList<StorefrontProductDto>>> GetStorefrontFavorites(ISender sender)
        => TypedResults.Ok(await sender.Send(new GetStorefrontFavoritesQuery()));

    public static async Task<Ok<IReadOnlyList<StorefrontProductDto>>> AddStorefrontFavorite(ISender sender, AddStorefrontFavoriteBody body)
        => TypedResults.Ok(await sender.Send(new AddStorefrontFavoriteCommand(body.Slug ?? string.Empty)));

    public static async Task<Ok<IReadOnlyList<StorefrontProductDto>>> RemoveStorefrontFavorite(ISender sender, string slug)
        => TypedResults.Ok(await sender.Send(new RemoveStorefrontFavoriteCommand(slug)));

    public static async Task<Ok<IReadOnlyList<StorefrontProductDto>>> MergeStorefrontFavorites(ISender sender, MergeStorefrontFavoritesBody body)
        => TypedResults.Ok(await sender.Send(new MergeStorefrontFavoritesCommand { Slugs = body.Slugs ?? [] }));

    public record AddStorefrontFavoriteBody(string? Slug);

    public record MergeStorefrontFavoritesBody(List<string>? Slugs);

    public record RequestStorefrontReturnBody(string? Note);
}
