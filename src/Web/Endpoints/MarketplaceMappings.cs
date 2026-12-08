using Tasko.Application.Sales.Marketplace.Commands.UpsertMarketplaceMapping;
using Tasko.Application.Sales.Marketplace.Queries.GetMarketplaceMappings;
using Tasko.Application.Sales.Marketplace.Queries.GetMarketplaceSyncQueue;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class MarketplaceMappings : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.Channels));
        groupBuilder.MapGet(GetMarketplaceMappings);
        groupBuilder.MapPut(UpsertMarketplaceMapping, "");
        groupBuilder.MapGet(GetMarketplaceSyncQueue, "syncs");
    }

    public static async Task<Ok<IReadOnlyList<MarketplaceMappingDto>>> GetMarketplaceMappings(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetMarketplaceMappingsQuery()));
    }

    public static async Task<Ok<int>> UpsertMarketplaceMapping(ISender sender, UpsertMarketplaceMappingCommand command)
    {
        return TypedResults.Ok(await sender.Send(command));
    }

    public static async Task<Ok<IReadOnlyList<MarketplaceSyncQueueItemDto>>> GetMarketplaceSyncQueue(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetMarketplaceSyncQueueQuery()));
    }
}
