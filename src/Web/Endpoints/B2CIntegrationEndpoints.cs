using Tasko.Application.Common.Interfaces;
using Tasko.Application.Sales.Storefront;
using Tasko.Application.Sales.Storefront.Commands.SyncB2CProductsExternal;
using Tasko.Application.Sales.Storefront.Queries.GetB2CIntegrationSchemaInfo;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Tasko.Web.Endpoints;

public class B2CIntegrationEndpoints : IEndpointGroup
{
    public static string? RoutePrefix => "/api/b2c-integration";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.AllowAnonymous();
        groupBuilder.MapPost(SyncProducts, "sync-products");
        groupBuilder.MapGet(SchemaInfo, "schema-info");
    }

    public static async Task<Results<Ok<SyncB2CProductsExternalResult>, UnauthorizedHttpResult, ValidationProblem>> SyncProducts(
        HttpRequest httpRequest,
        IApplicationDbContext context,
        ISender sender,
        SyncB2CProductsExternalCommand command,
        CancellationToken cancellationToken)
    {
        if (!await TryAuthorizeAsync(httpRequest, context, cancellationToken))
        {
            return TypedResults.Unauthorized();
        }

        return TypedResults.Ok(await sender.Send(command, cancellationToken));
    }

    public static async Task<Results<Ok<B2CIntegrationSchemaInfoDto>, UnauthorizedHttpResult>> SchemaInfo(
        HttpRequest httpRequest,
        IApplicationDbContext context,
        ISender sender,
        CancellationToken cancellationToken)
    {
        if (!await TryAuthorizeAsync(httpRequest, context, cancellationToken))
        {
            return TypedResults.Unauthorized();
        }

        return TypedResults.Ok(await sender.Send(new GetB2CIntegrationSchemaInfoQuery(), cancellationToken));
    }

    private static async Task<bool> TryAuthorizeAsync(
        HttpRequest request,
        IApplicationDbContext context,
        CancellationToken cancellationToken)
    {
        if (!request.Headers.TryGetValue("X-B2C-Api-Key", out var values))
        {
            return false;
        }

        var apiKey = values.ToString();
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return false;
        }

        // Düz anahtar saklanmaz: özetler sabit zamanlı karşılaştırılır.
        var hashes = await context.B2CIntegrationConfigs.AsNoTracking()
            .Where(item => item.ApiKeyHash != null)
            .Select(item => item.ApiKeyHash)
            .ToListAsync(cancellationToken);
        var matched = false;
        foreach (var hash in hashes)
        {
            matched |= B2CApiKeys.Matches(hash, apiKey);
        }

        return matched;
    }
}
