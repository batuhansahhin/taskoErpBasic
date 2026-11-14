using ErpLite.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using ErpLite.Application.Inventory.StockEntries.Commands.PostStockEntry;
using ErpLite.Application.Inventory.StockEntries.Queries.GetStockEntries;
using ErpLite.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using ErpLite.Domain.Enums;
using Microsoft.AspNetCore.Http.HttpResults;

namespace ErpLite.Web.Endpoints;

public class StockEntries : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization();

        groupBuilder.MapGet(GetStockEntries);
        groupBuilder.MapGet(GetStockEntryLookups, "lookups");
        groupBuilder.MapPost(CreateStockEntry);
        groupBuilder.MapPost(PostStockEntry, "{id}/post");
    }

    [EndpointSummary("List stock documents of one type")]
    [EndpointDescription("Returns the shared stock-document list filtered by document type. Manuel Giriş uses ManualEntry.")]
    public static async Task<Ok<IReadOnlyList<StockEntryListItemDto>>> GetStockEntries(
        ISender sender,
        StockDocumentType documentType)
    {
        var items = await sender.Send(new GetStockEntriesQuery(documentType));

        return TypedResults.Ok(items);
    }

    [EndpointSummary("Lookups for the stock document form")]
    [EndpointDescription("Returns warehouses and active stock cards for the current company.")]
    public static async Task<Ok<StockEntryLookupsDto>> GetStockEntryLookups(ISender sender)
    {
        var lookups = await sender.Send(new GetStockEntryLookupsQuery());

        return TypedResults.Ok(lookups);
    }

    [EndpointSummary("Create a draft stock document")]
    [EndpointDescription("Creates a draft. Stock and current-account ledgers are unchanged until the document is posted.")]
    public static async Task<Created<int>> CreateStockEntry(ISender sender, CreateStockEntryCommand command)
    {
        var id = await sender.Send(command);

        return TypedResults.Created($"/api/StockEntries/{id}", id);
    }

    [EndpointSummary("Post a stock document")]
    [EndpointDescription("Posts the draft. Manuel Giriş increases stock and writes no current-account movement.")]
    public static async Task<NoContent> PostStockEntry(ISender sender, int id)
    {
        await sender.Send(new PostStockEntryCommand(id));

        return TypedResults.NoContent();
    }
}
