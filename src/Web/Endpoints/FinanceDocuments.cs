using Tasko.Application.Finance.FinanceDocuments;
using Tasko.Application.Finance.Import;
using Tasko.Domain.Enums;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class FinanceDocuments : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.Finance));

        groupBuilder.MapGet(GetFinanceDocumentImportTemplate, "import-template");
        groupBuilder.MapPost(ImportFinanceDocuments, "import").DisableAntiforgery();
        groupBuilder.MapGet(GetFinanceDocuments);
        groupBuilder.MapGet(GetFinanceDocument, "{id:int}");
        groupBuilder.MapPost(CreateFinanceDocument);
        groupBuilder.MapPut(UpdateFinanceDocument, "{id:int}");
        groupBuilder.MapPost(PostFinanceDocument, "{id:int}/post");
        groupBuilder.MapDelete(DeleteFinanceDocument, "{id:int}");
    }

    [EndpointSummary("List finance documents")]
    [EndpointDescription("Returns collection, payment, transfer, virement and opening documents; optionally filtered by type.")]
    public static async Task<Ok<IReadOnlyList<FinanceDocumentListItemDto>>> GetFinanceDocuments(ISender sender, FinanceDocumentType? documentType = null)
    {
        return TypedResults.Ok(await sender.Send(new GetFinanceDocumentsQuery(documentType)));
    }

    [EndpointSummary("Get a finance document with its lines")]
    public static async Task<Ok<FinanceDocumentDetailDto>> GetFinanceDocument(ISender sender, int id)
    {
        return TypedResults.Ok(await sender.Send(new GetFinanceDocumentQuery(id)));
    }

    [EndpointSummary("Create a draft finance document")]
    [EndpointDescription("Type rules and debit = credit balance are checked on the draft. Ledgers change only when the document is posted.")]
    public static async Task<Created<int>> CreateFinanceDocument(ISender sender, SaveFinanceDocumentCommand command)
    {
        var id = await sender.Send(command with { Id = null });
        return TypedResults.Created($"/api/FinanceDocuments/{id}", id);
    }

    [EndpointSummary("Update a draft finance document")]
    public static async Task<Ok<int>> UpdateFinanceDocument(ISender sender, int id, SaveFinanceDocumentCommand command)
    {
        return TypedResults.Ok(await sender.Send(command with { Id = id }));
    }

    [EndpointSummary("Post a finance document")]
    [EndpointDescription("Writes customer and supplier ledger lines; cash and bank balances are the sum of posted lines. A posted document cannot change.")]
    public static async Task<NoContent> PostFinanceDocument(ISender sender, int id)
    {
        await sender.Send(new PostFinanceDocumentCommand(id));
        return TypedResults.NoContent();
    }

    [EndpointSummary("Delete a draft finance document")]
    public static async Task<NoContent> DeleteFinanceDocument(ISender sender, int id)
    {
        await sender.Send(new DeleteFinanceDocumentCommand(id));
        return TypedResults.NoContent();
    }

    [EndpointSummary("Download the finance document import template")]
    public static async Task<IResult> GetFinanceDocumentImportTemplate(ISender sender, CancellationToken cancellationToken)
    {
        var content = await sender.Send(new GetFinanceDocumentTemplateQuery(), cancellationToken);
        return Results.File(content, ExcelUpload.ContentType, "finans-fisi-aktarim-sablonu.xlsx");
    }

    [EndpointSummary("Import finance documents from Excel")]
    [EndpointDescription("dryRun=true yalnız satır raporunu döner. Tek satır hatalıysa hiçbir kayıt yazılmaz.")]
    public static async Task<Results<Ok<FinanceImportDto>, BadRequest<string>>> ImportFinanceDocuments(
        ISender sender,
        HttpRequest request,
        bool dryRun = true,
        CancellationToken cancellationToken = default)
    {
        var content = await ExcelUpload.ReadAsync(request, cancellationToken);
        return content is null
            ? TypedResults.BadRequest("Excel dosyası gerekli.")
            : TypedResults.Ok(await sender.Send(new ImportFinanceDocumentsCommand(content, dryRun), cancellationToken));
    }
}
