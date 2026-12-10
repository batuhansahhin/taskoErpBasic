using Tasko.Application.Sales.Marketplace.Queries.GetMarketplaceSettlements;
using Tasko.Domain.Enums;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class MarketplaceSettlements : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.Settlements));
        groupBuilder.MapGet(GetMarketplaceSettlements);
    }

    public static async Task<Ok<MarketplaceSettlementsDto>> GetMarketplaceSettlements(ISender sender, SalesChannel? channel)
    {
        return TypedResults.Ok(await sender.Send(new GetMarketplaceSettlementsQuery(channel)));
    }
}
