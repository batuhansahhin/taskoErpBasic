using Tasko.Application.Finance.EArchive.Commands.CancelEArchiveInvoice;
using Tasko.Application.Finance.EArchive.Commands.IssueEArchiveInvoices;
using Tasko.Application.Finance.EArchive.Commands.SaveEArchiveCredential;
using Tasko.Application.Finance.EArchive.Queries.GetEArchiveCredentials;
using Tasko.Application.Finance.EArchive.Queries.GetEArchivePool;
using Microsoft.AspNetCore.Http.HttpResults;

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
}

public record CancelEArchiveInvoiceBody(string? Reason);
