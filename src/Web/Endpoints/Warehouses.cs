using Tasko.Application.Inventory.Warehouses;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class Warehouses : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.InventoryRead));
        groupBuilder.MapGet(GetWarehouses);
        groupBuilder.MapPost(CreateWarehouse);
        groupBuilder.MapPut(UpdateWarehouse, "{id:int}");
        groupBuilder.MapDelete(DeleteWarehouse, "{id:int}");
    }

    public static async Task<Ok<IReadOnlyList<WarehouseDto>>> GetWarehouses(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetWarehousesQuery()));
    }

    public static async Task<Created<WarehouseDto>> CreateWarehouse(ISender sender, SaveWarehouseCommand command)
    {
        var created = await sender.Send(command with { Id = null });
        return TypedResults.Created($"/api/Warehouses/{created.Id}", created);
    }

    public static async Task<Ok<WarehouseDto>> UpdateWarehouse(ISender sender, int id, SaveWarehouseCommand command)
    {
        return TypedResults.Ok(await sender.Send(command with { Id = id }));
    }

    public static async Task<NoContent> DeleteWarehouse(ISender sender, int id)
    {
        await sender.Send(new DeleteWarehouseCommand(id));
        return TypedResults.NoContent();
    }
}
