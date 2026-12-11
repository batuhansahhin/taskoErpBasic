using Tasko.Application.Finance.EArchive.Commands.AttachExternalEArchiveInvoice;
using Tasko.Application.Finance.EArchive.Commands.CancelEArchiveInvoice;
using Tasko.Application.Finance.EArchive.Commands.IssueEArchiveInvoices;
using Tasko.Application.Finance.EArchive.Commands.SaveEArchiveCredential;
using Tasko.Application.Finance.EArchive.Queries.GetEArchiveCredentials;
using Tasko.Application.Finance.EArchive.Queries.GetEArchiveInvoiceDetails;
using Tasko.Application.Finance.EArchive.Queries.GetEArchiveInvoicePdf;
using Tasko.Application.Finance.EArchive.Queries.GetEArchivePool;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Tasko.Web.Endpoints;

public class EArchiveInvoices : IEndpointGroup
{
    public static string? RoutePrefix => "/api/e-archive-invoices";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.Finance));
        groupBuilder.MapGet(GetEArchivePool);
        groupBuilder.MapGet(GetEArchivePoolCounts, "counts");
        groupBuilder.MapPost(IssueEArchiveInvoices);
        groupBuilder.MapPost(CancelEArchiveInvoice, "{documentId}/cancel");
        groupBuilder.MapGet(GetEArchiveInvoiceDetails, "{documentId:int}/details");
        groupBuilder.MapPost(AttachExternalEArchiveInvoice, "{documentId:int}/external-invoice");
        groupBuilder.MapGet(GetEArchiveCredentials, "credentials");
        groupBuilder.MapPut(SaveEArchiveCredential, "credentials");
    }

    public static async Task<Ok<IReadOnlyList<EArchivePoolItemDto>>> GetEArchivePool(ISender sender, bool invoiced = false, EArchivePoolStatus? status = null)
    {
        return TypedResults.Ok(await sender.Send(new GetEArchivePoolQuery(invoiced) { Status = status }));
    }

    public static async Task<Ok<EArchivePoolCountsDto>> GetEArchivePoolCounts(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetEArchivePoolCountsQuery()));
    }

    public static async Task<Ok<IReadOnlyList<IssuedEArchiveInvoiceDto>>> IssueEArchiveInvoices(ISender sender, IssueEArchiveInvoicesCommand command)
    {
        return TypedResults.Ok(await sender.Send(command));
    }

    public static async Task<NoContent> CancelEArchiveInvoice(ISender sender, int documentId, CancelEArchiveInvoiceBody? body)
    {
        await sender.Send(new CancelEArchiveInvoiceCommand { DocumentId = documentId, Reason = body?.Reason });
        return TypedResults.NoContent();
    }

    public static async Task<Ok<IReadOnlyList<EArchiveCredentialDto>>> GetEArchiveCredentials(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetEArchiveCredentialsQuery()));
    }

    public static async Task<NoContent> SaveEArchiveCredential(ISender sender, SaveEArchiveCredentialCommand command)
    {
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    public static async Task<Ok<EArchiveInvoiceDetailsDto>> GetEArchiveInvoiceDetails(ISender sender, int documentId)
    {
        return TypedResults.Ok(await sender.Send(new GetEArchiveInvoiceDetailsQuery(documentId)));
    }

    /// <summary>Çok parçalı form: <c>invoiceNo</c>, <c>invoiceDate</c> (yyyy-MM-dd), isteğe bağlı <c>ettn</c> ve <c>file</c> (PDF).</summary>
    public static async Task<Results<Ok<AttachedEArchiveInvoiceDto>, BadRequest<ProblemDetails>>> AttachExternalEArchiveInvoice(
        ISender sender,
        int documentId,
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        if (!request.HasFormContentType)
        {
            return TypedResults.BadRequest(new ProblemDetails { Title = "Fatura PDF'i çok parçalı form ile gönderilir." });
        }

        var form = await request.ReadFormAsync(cancellationToken);
        var file = form.Files.GetFile("file");
        DateOnly? invoiceDate = DateOnly.TryParseExact(form["invoiceDate"].ToString(), "yyyy-MM-dd", out var parsed) ? parsed : null;
        await using var pdf = file?.OpenReadStream();
        return TypedResults.Ok(await sender.Send(new AttachExternalEArchiveInvoiceCommand
        {
            DocumentId = documentId,
            InvoiceNo = form["invoiceNo"].ToString(),
            InvoiceDate = invoiceDate,
            Ettn = form["ettn"].ToString(),
            Pdf = pdf,
            PdfLength = file?.Length ?? 0
        }, cancellationToken));
    }
}

/// <summary>Anahtarlı fatura PDF linki; vitrin müşterisi ve pazaryeri oturum açmadan açar.</summary>
public class EArchiveInvoicePdfs : IEndpointGroup
{
    public static string? RoutePrefix => "/api/e-archive-invoices/pdf";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.AllowAnonymous();
        groupBuilder.MapGet(GetEArchiveInvoicePdf, "{token}");
    }

    public static async Task<IResult> GetEArchiveInvoicePdf(ISender sender, string token, CancellationToken cancellationToken)
    {
        var pdf = await sender.Send(new GetEArchiveInvoicePdfQuery(token), cancellationToken);
        return pdf is null
            ? TypedResults.NotFound()
            : TypedResults.File(pdf.Content, "application/pdf", pdf.FileName, enableRangeProcessing: false);
    }
}

public record CancelEArchiveInvoiceBody(string? Reason);
