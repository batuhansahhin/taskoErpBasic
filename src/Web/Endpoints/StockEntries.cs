using Tasko.Application.Common.Interfaces;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Commands.PostStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntries;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Inventory.StockEntries.Queries.ParseStockEntryExcel;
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
        groupBuilder.MapGet(GetExcelTemplate, "excel-template");
        groupBuilder.MapPost(ParseExcel, "excel-parse").DisableAntiforgery();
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

    private const long MaxExcelBytes = 5 * 1024 * 1024;

    [EndpointSummary("Download the stock entry Excel template")]
    [EndpointDescription("Devir Girişi / Manuel Giriş template, or the Sayım template with kind=count: row 1 headers (required in red), row 2 an example that is not read.")]
    public static IResult GetExcelTemplate(IStockEntryWorkbook workbook, string? kind = null)
    {
        var excelKind = ExcelKind(kind);
        var fileName = excelKind == StockEntryExcelKind.Count ? "sayim-sablonu.xlsx" : "stok-giris-sablonu.xlsx";
        return Results.File(workbook.CreateTemplate(excelKind), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    [EndpointSummary("Parse a filled stock entry Excel")]
    [EndpointDescription("Resolves rows by stock code or barcode and returns valid lines plus row-numbered errors. Creates no document.")]
    public static async Task<Results<Ok<StockEntryExcelImportDto>, BadRequest<string>>> ParseExcel(
        ISender sender,
        HttpRequest request,
        string? kind = null,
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

        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            return TypedResults.BadRequest("Yalnız .xlsx dosyası yüklenebilir.");
        }

        if (file.Length > MaxExcelBytes)
        {
            return TypedResults.BadRequest("Excel dosyası en fazla 5 MB olabilir.");
        }

        using var memory = new MemoryStream();
        await file.CopyToAsync(memory, cancellationToken);
        return TypedResults.Ok(await sender.Send(new ParseStockEntryExcelQuery(memory.ToArray(), ExcelKind(kind)), cancellationToken));
    }

    /// <summary><c>kind=count</c> sayım şablonu; boş veya başka değer giriş (Devir / Manuel Giriş) şablonu.</summary>
    private static StockEntryExcelKind ExcelKind(string? kind) =>
        string.Equals(kind, "count", StringComparison.OrdinalIgnoreCase) ? StockEntryExcelKind.Count : StockEntryExcelKind.Entry;
}
