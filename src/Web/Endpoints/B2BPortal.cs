using Tasko.Application.Sales.B2B.Commands.LoginB2B;
using Tasko.Application.Sales.B2B.Commands.PlaceB2BOrder;
using Tasko.Application.Sales.B2B.Queries.GetB2BAccount;
using Tasko.Application.Sales.B2B.Queries.GetB2BCatalog;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class B2BPortal : IEndpointGroup
{
    public static string? RoutePrefix => "/api/b2b";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.AllowAnonymous();
        groupBuilder.MapPost(LoginB2B, "login");
        groupBuilder.MapGet(GetB2BCatalog, "catalog");
        groupBuilder.MapGet(GetB2BAccount, "account");
        groupBuilder.MapPost(PlaceB2BOrder, "orders");
    }

    public static async Task<Ok<B2BLoginDto>> LoginB2B(ISender sender, LoginB2BCommand command)
    {
        return TypedResults.Ok(await sender.Send(command));
    }

    // Bayi kimliği Application katmanında [PortalAuthorize(Dealer)] ile doğrulanır (geçersiz/pasif → 401).
    public static async Task<Ok<IReadOnlyList<B2BCatalogItemDto>>> GetB2BCatalog(ISender sender)
        => TypedResults.Ok(await sender.Send(new GetB2BCatalogQuery()));

    public static async Task<Ok<B2BAccountDto>> GetB2BAccount(ISender sender)
        => TypedResults.Ok(await sender.Send(new GetB2BAccountQuery()));

    public static async Task<Created<B2BOrderResultDto>> PlaceB2BOrder(ISender sender, PlaceB2BOrderCommand command)
    {
        var created = await sender.Send(command);
        return TypedResults.Created($"/api/b2b/orders/{created.Id}", created);
    }
}
