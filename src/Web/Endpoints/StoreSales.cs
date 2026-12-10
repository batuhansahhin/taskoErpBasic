using Tasko.Application.Sales.StoreSales;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class StoreSales : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.StoreSales));

        groupBuilder.MapGet(GetStoreSales);
        groupBuilder.MapGet(GetStoreSaleForm, "form");
        groupBuilder.MapGet(SearchStoreSaleItems, "items");
        groupBuilder.MapGet(GetStoreSale, "{id:int}");
        groupBuilder.MapPost(CreateStoreSale);
        groupBuilder.MapPut(UpdateStoreSale, "{id:int}");
        groupBuilder.MapPost(PostStoreSale, "{id:int}/post");
        groupBuilder.MapDelete(DeleteStoreSale, "{id:int}");
    }

    [EndpointSummary("List store sales")]
    public static async Task<Ok<IReadOnlyList<StoreSaleListItemDto>>> GetStoreSales(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetStoreSalesQuery()));
    }

    [EndpointSummary("Lookups for the store sale form")]
    public static async Task<Ok<StoreSaleFormDto>> GetStoreSaleForm(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetStoreSaleFormQuery()));
    }

    [EndpointSummary("Find stock or service cards for a sale")]
    [EndpointDescription("Exact barcode or code match first (scanner); otherwise code, name or barcode contains the term.")]
    public static async Task<Ok<IReadOnlyList<StoreSaleItemDto>>> SearchStoreSaleItems(ISender sender, string term, int? warehouseId = null)
    {
        return TypedResults.Ok(await sender.Send(new SearchStoreSaleItemsQuery(term, warehouseId)));
    }

    [EndpointSummary("Get a store sale")]
    public static async Task<Ok<StoreSaleDetailDto>> GetStoreSale(ISender sender, int id)
    {
        return TypedResults.Ok(await sender.Send(new GetStoreSaleQuery(id)));
    }

    [EndpointSummary("Create a store sale")]
    [EndpointDescription("complete=true saves and posts in one transaction: stock, customer ledger and cash/bank collections.")]
    public static async Task<Created<StoreSaleSavedDto>> CreateStoreSale(ISender sender, SaveStoreSaleCommand command)
    {
        var saved = await sender.Send(command with { Id = null });
        return TypedResults.Created($"/api/StoreSales/{saved.Id}", saved);
    }

    [EndpointSummary("Update a draft store sale")]
    public static async Task<Ok<StoreSaleSavedDto>> UpdateStoreSale(ISender sender, int id, SaveStoreSaleCommand command)
    {
        return TypedResults.Ok(await sender.Send(command with { Id = id }));
    }

    [EndpointSummary("Post a draft store sale")]
    public static async Task<NoContent> PostStoreSale(ISender sender, int id)
    {
        await sender.Send(new PostStoreSaleCommand(id));
        return TypedResults.NoContent();
    }

    [EndpointSummary("Delete a draft store sale")]
    public static async Task<NoContent> DeleteStoreSale(ISender sender, int id)
    {
        await sender.Send(new DeleteStoreSaleCommand(id));
        return TypedResults.NoContent();
    }
}
