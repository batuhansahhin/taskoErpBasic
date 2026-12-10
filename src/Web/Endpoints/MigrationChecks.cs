using Tasko.Application.Migration;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

/// <summary>Sprint 10.3: veri göçü doğrulama raporu (salt okuma).</summary>
public class MigrationChecks : IEndpointGroup
{
    public static string? RoutePrefix => "/api/MigrationChecks";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.Finance));
        groupBuilder.MapGet(GetMigrationChecks);
        groupBuilder.MapGet(GetMigrationBalanceTemplate, "template");
        groupBuilder.MapPost(CompareMigrationBalances, "compare").DisableAntiforgery();
    }

    public static async Task<Ok<MigrationChecksDto>> GetMigrationChecks(ISender sender, CancellationToken cancellationToken)
    {
        return TypedResults.Ok(await sender.Send(new GetMigrationChecksQuery(), cancellationToken));
    }

    public static async Task<IResult> GetMigrationBalanceTemplate(ISender sender, CancellationToken cancellationToken)
    {
        var content = await sender.Send(new GetMigrationBalanceTemplateQuery(), cancellationToken);
        return Results.File(content, ExcelUpload.ContentType, "bakiye-kontrol-sablonu.xlsx");
    }

    [EndpointSummary("Compare migrated balances with a control file")]
    public static async Task<Results<Ok<MigrationBalanceComparisonDto>, BadRequest<string>>> CompareMigrationBalances(
        ISender sender,
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        var content = await ExcelUpload.ReadAsync(request, cancellationToken);
        return content is null
            ? TypedResults.BadRequest("Excel dosyası gerekli.")
            : TypedResults.Ok(await sender.Send(new CompareMigrationBalancesQuery(content), cancellationToken));
    }
}
