using Tasko.Application.Inventory.StockCategories.Queries.GetStockCategories;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class Categories : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.InventoryRead));
        groupBuilder.MapGet(GetCategories);
    }

    public static async Task<Ok<IReadOnlyList<StockCategoryListItemDto>>> GetCategories(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetStockCategoriesQuery()));
    }
}
