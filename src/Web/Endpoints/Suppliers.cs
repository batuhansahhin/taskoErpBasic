using Tasko.Application.Parties.Import;
using Tasko.Application.Parties;
using Tasko.Application.Parties.Suppliers.Commands.CreateSupplier;
using Tasko.Application.Parties.Suppliers.Commands.DeleteSupplier;
using Tasko.Application.Parties.Suppliers.Commands.RecordSupplierOpeningBalance;
using Tasko.Application.Parties.Suppliers.Commands.RecordSupplierPayment;
using Tasko.Application.Parties.Suppliers.Commands.UpdateSupplier;
using Tasko.Application.Parties.Suppliers.Queries.GetSupplierDetail;
using Tasko.Application.Parties.Suppliers.Queries.GetSupplierForm;
using Tasko.Application.Parties.Suppliers.Queries.GetSuppliers;
using Tasko.Application.Parties.Suppliers.Queries.GetSupplierSummaryReport;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class Suppliers : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.PartiesRead));
        groupBuilder.MapGet(GetSupplierImportTemplate, "import-template");
        groupBuilder.MapPost(ImportSupplierCards, "import").DisableAntiforgery();
        groupBuilder.MapGet(GetSuppliers);
        groupBuilder.MapGet(GetSupplierForm, "form");
        groupBuilder.MapGet(GetSupplierDetail, "{id:int}");
        groupBuilder.MapGet(GetSupplierSummaryReport, "{id:int}/summary-report");
        groupBuilder.MapPost(CreateSupplier);
        groupBuilder.MapPut(UpdateSupplier, "{id:int}");
        groupBuilder.MapDelete(DeleteSupplier, "{id:int}");
        groupBuilder.MapPost(RecordSupplierPayment, "{id:int}/payments");
        groupBuilder.MapPost(RecordSupplierOpeningBalance, "{id:int}/opening-balance");
    }

    public static async Task<Ok<IReadOnlyList<SupplierListItemDto>>> GetSuppliers(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetSuppliersQuery()));
    }

    public static async Task<Ok<PartyFormDto>> GetSupplierForm(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetSupplierFormQuery()));
    }

    public static async Task<Ok<SupplierDetailDto>> GetSupplierDetail(ISender sender, int id)
    {
        return TypedResults.Ok(await sender.Send(new GetSupplierDetailQuery(id)));
    }

    public static async Task<Ok<PartySummaryReportDto>> GetSupplierSummaryReport(ISender sender, int id, int? year)
    {
        return TypedResults.Ok(await sender.Send(new GetSupplierSummaryReportQuery(id, year)));
    }

    public static async Task<NoContent> UpdateSupplier(ISender sender, int id, UpdateSupplierCommand command)
    {
        await sender.Send(command with { SupplierId = id });
        return TypedResults.NoContent();
    }

    public static async Task<NoContent> DeleteSupplier(ISender sender, int id)
    {
        await sender.Send(new DeleteSupplierCommand(id));
        return TypedResults.NoContent();
    }

    public static async Task<Created<int>> CreateSupplier(ISender sender, CreateSupplierCommand command)
    {
        var id = await sender.Send(command);
        return TypedResults.Created($"/api/Suppliers/{id}", id);
    }

    public static async Task<Ok<SupplierBalanceDto>> RecordSupplierPayment(ISender sender, int id, RecordSupplierPaymentCommand command)
    {
        return TypedResults.Ok(await sender.Send(command with { SupplierId = id }));
    }

    public static async Task<Ok<SupplierBalanceDto>> RecordSupplierOpeningBalance(ISender sender, int id, RecordSupplierOpeningBalanceCommand command)
    {
        return TypedResults.Ok(await sender.Send(command with { SupplierId = id }));
    }

    [EndpointSummary("Download the card import template")]
    [EndpointDescription("Müşteri Kartı Aktarım Şablonu kolonlarıyla örnek satırlı Excel dosyası.")]
    public static async Task<IResult> GetSupplierImportTemplate(ISender sender, CancellationToken cancellationToken)
    {
        var content = await sender.Send(new GetPartyCardTemplateQuery(true), cancellationToken);
        return Results.File(content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "tedarikci-karti-aktarim-sablonu.xlsx");
    }

    [EndpointSummary("Import cards from Excel")]
    [EndpointDescription("dryRun=true yalnız satır raporunu döner. Tek satır hatalıysa hiçbir kart yazılmaz.")]
    public static async Task<Results<Ok<PartyCardImportDto>, BadRequest<string>>> ImportSupplierCards(
        ISender sender,
        HttpRequest request,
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
        return TypedResults.Ok(await sender.Send(new ImportPartyCardsCommand(true, memory.ToArray(), dryRun), cancellationToken));
    }
}
