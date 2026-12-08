using Tasko.Application.Common.Interfaces;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Commands.ImportOpeningStock;
using Tasko.Application.Inventory.StockEntries.Commands.PostStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntries;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Domain.Enums;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class StockEntries : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.StockMovements));

        groupBuilder.MapGet(GetStockEntries);
        groupBuilder.MapGet(GetStockEntryLookups, "lookups");
        groupBuilder.MapGet(GetStockEntry, "{id:int}");
        groupBuilder.MapPost(CreateStockEntry);
        groupBuilder.MapPost(PostStockEntry, "{id}/post");
        groupBuilder.MapGet(GetOpeningTemplate, "opening-template");
        groupBuilder.MapPost(ImportOpeningStock, "opening-import").DisableAntiforgery();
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
    public static async Task<Ok<StockEntryDetailDto>> GetStockEntry(ISender sender, int id)
    {
        return TypedResults.Ok(await sender.Send(new GetStockEntryQuery(id)));
    }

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

    public static async Task<IResult> GetOpeningTemplate(IOpeningStockWorkbook workbook)
    {
        return Results.File(workbook.CreateTemplate(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "devir-sablonu.xlsx");
    }

    public static async Task<Results<Ok<OpeningStockImportDto>, BadRequest<string>>> ImportOpeningStock(
        ISender sender,
        HttpRequest request,
        int warehouseId,
        DateOnly documentDate,
        bool dryRun = true,
        CancellationToken cancellationToken = default)
    {
        if (!request.HasFormContentType)
        {
            return TypedResults.BadRequest("Excel dosyası gerekli.");
        }

        var form = await request.ReadFormAsync(cancellationToken);
        var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
        if (file is null || file.Length == 0)
        {
            return TypedResults.BadRequest("Excel dosyası gerekli.");
        }

        using var memory = new MemoryStream();
        await file.CopyToAsync(memory, cancellationToken);
        return TypedResults.Ok(await sender.Send(new ImportOpeningStockCommand(warehouseId, documentDate, memory.ToArray(), dryRun), cancellationToken));
    }
}
