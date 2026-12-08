using Tasko.Application.Common.Interfaces;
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

    public static async Task<Results<Ok<IReadOnlyList<B2BCatalogItemDto>>, UnauthorizedHttpResult>> GetB2BCatalog(
        ISender sender,
        HttpRequest request,
        IDealerSession session)
    {
        if (!TryDealer(request, session, out var customerId))
        {
            return TypedResults.Unauthorized();
        }

        return TypedResults.Ok(await sender.Send(new GetB2BCatalogQuery(customerId)));
    }

    public static async Task<Results<Ok<B2BAccountDto>, UnauthorizedHttpResult>> GetB2BAccount(
        ISender sender,
        HttpRequest request,
        IDealerSession session)
    {
        if (!TryDealer(request, session, out var customerId))
        {
            return TypedResults.Unauthorized();
        }

        return TypedResults.Ok(await sender.Send(new GetB2BAccountQuery(customerId)));
    }

    public static async Task<Results<Created<B2BOrderResultDto>, UnauthorizedHttpResult>> PlaceB2BOrder(
        ISender sender,
        PlaceB2BOrderCommand command,
        HttpRequest request,
        IDealerSession session)
    {
        if (!TryDealer(request, session, out var customerId))
        {
            return TypedResults.Unauthorized();
        }

        var created = await sender.Send(command with { CustomerId = customerId });
        return TypedResults.Created($"/api/b2b/orders/{created.Id}", created);
    }

    private static bool TryDealer(HttpRequest request, IDealerSession session, out int customerId)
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
