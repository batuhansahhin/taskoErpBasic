using Tasko.Application.Inventory.StockCategories.Commands.CreateStockCategory;
using Tasko.Application.Inventory.StockCategories.Commands.DeleteStockCategory;
using Tasko.Application.Inventory.StockCategories.Commands.UpdateStockCategory;
using Tasko.Application.Inventory.StockCategories.Queries.GetStockCategories;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class StockCategories : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.InventoryRead));
        groupBuilder.MapGet(GetStockCategories);
        groupBuilder.MapPost(CreateStockCategory);
        groupBuilder.MapPut(UpdateStockCategory, "{id:int}");
        groupBuilder.MapDelete(DeleteStockCategory, "{id:int}");
    }

    public static async Task<Ok<IReadOnlyList<StockCategoryListItemDto>>> GetStockCategories(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetStockCategoriesQuery()));
    }

    public static async Task<Created<int>> CreateStockCategory(ISender sender, CreateStockCategoryCommand command)
    {
        var id = await sender.Send(command);
        return TypedResults.Created($"/api/StockCategories/{id}", id);
    }

    public static async Task<NoContent> UpdateStockCategory(ISender sender, int id, UpdateStockCategoryCommand command)
    {
        await sender.Send(command with { Id = id });
        return TypedResults.NoContent();
    }

    public static async Task<NoContent> DeleteStockCategory(ISender sender, int id)
    {
        await sender.Send(new DeleteStockCategoryCommand(id));
        return TypedResults.NoContent();
    }
}
