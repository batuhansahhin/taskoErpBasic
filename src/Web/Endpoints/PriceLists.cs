using Microsoft.AspNetCore.Http.HttpResults;
using Tasko.Application.Inventory.PriceLists;
using Tasko.Application.Inventory.PriceLists.Commands;
using Tasko.Application.Inventory.PriceLists.Queries;
using Tasko.Domain.Enums;

namespace Tasko.Web.Endpoints;

public class PriceLists : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.PriceLists));
        groupBuilder.MapGet(GetPriceLists);
        groupBuilder.MapGet(GetPriceListDetail, "{id:int}");
        groupBuilder.MapPost(CreatePriceList);
        groupBuilder.MapPut(UpdatePriceList, "{id:int}");
        groupBuilder.MapPost(CopyPriceList, "{id:int}/copy");
        groupBuilder.MapDelete(DeletePriceList, "{id:int}");
    }

    public static async Task<Ok<IReadOnlyList<PriceListSummaryDto>>> GetPriceLists(ISender sender, PriceKind? kind = null)
    {
        return TypedResults.Ok(await sender.Send(new GetPriceListsQuery(kind)));
    }

    public static async Task<Ok<PriceListDetailDto>> GetPriceListDetail(ISender sender, int id)
    {
        return TypedResults.Ok(await sender.Send(new GetPriceListDetailQuery(id)));
    }

    public static async Task<Created<int>> CreatePriceList(ISender sender, CreatePriceListCommand command)
    {
        var id = await sender.Send(command);
        return TypedResults.Created($"/api/PriceLists/{id}", id);
    }

    public static async Task<NoContent> UpdatePriceList(ISender sender, int id, UpdatePriceListCommand command)
    {
        await sender.Send(command with { Id = id });
        return TypedResults.NoContent();
    }

    public static async Task<Created<int>> CopyPriceList(ISender sender, int id, CopyPriceListCommand command)
    {
        var newId = await sender.Send(command with { SourceId = id });
        return TypedResults.Created($"/api/PriceLists/{newId}", newId);
    }

    public static async Task<NoContent> DeletePriceList(ISender sender, int id)
    {
        await sender.Send(new DeletePriceListCommand(id));
        return TypedResults.NoContent();
    }
}
