using Tasko.Application.Sales.Marketplace.Queries.GetPackingLabels;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class PackingLabels : IEndpointGroup
{
    public static string? RoutePrefix => "/api/packing-labels";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.OrdersRead));
        groupBuilder.MapGet(GetPackingLabels);
    }

    public static async Task<Ok<IReadOnlyList<PackingLabelDto>>> GetPackingLabels(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetPackingLabelsQuery()));
    }
}
