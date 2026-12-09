using Tasko.Application.Parties.Import;
using Tasko.Application.Parties;
using Tasko.Application.Parties.Customers.Commands.CreateCustomer;
using Tasko.Application.Parties.Customers.Commands.DeleteCustomer;
using Tasko.Application.Parties.Customers.Commands.UpdateCustomer;
using Tasko.Application.Parties.Customers.Commands.SetCustomerDealer;
using Tasko.Application.Parties.Customers.Commands.RecordCustomerCollection;
using Tasko.Application.Parties.Customers.Commands.RecordCustomerOpeningBalance;
using Tasko.Application.Parties.Customers.Queries.GetCustomerDetail;
using Tasko.Application.Parties.Customers.Queries.GetCustomerForm;
using Tasko.Application.Parties.Customers.Queries.GetCustomers;
using Tasko.Application.Parties.Customers.Queries.GetCustomerSummaryReport;
using Tasko.Application.Parties.Customers.Queries.SearchCustomers;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class Customers : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.PartiesRead));
        groupBuilder.MapGet(GetCustomerImportTemplate, "import-template");
        groupBuilder.MapPost(ImportCustomerCards, "import").DisableAntiforgery();
        groupBuilder.MapGet(GetCustomers);
        groupBuilder.MapGet(GetCustomerForm, "form");
        groupBuilder.MapGet(SearchCustomers, "search");
        groupBuilder.MapGet(GetCustomerDetail, "{id:int}");
        groupBuilder.MapGet(GetCustomerSummaryReport, "{id:int}/summary-report");
        groupBuilder.MapPost(CreateCustomer);
        groupBuilder.MapPut(UpdateCustomer, "{id:int}");
        groupBuilder.MapDelete(DeleteCustomer, "{id:int}");
        groupBuilder.MapPut(SetCustomerDealer, "{id:int}/dealer");
        groupBuilder.MapPost(RecordCustomerCollection, "{id:int}/collections");
        groupBuilder.MapPost(RecordCustomerOpeningBalance, "{id:int}/opening-balance");
    }

    public static async Task<Ok<IReadOnlyList<CustomerListItemDto>>> GetCustomers(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetCustomersQuery()));
    }

    public static async Task<Ok<PartyFormDto>> GetCustomerForm(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetCustomerFormQuery()));
    }

    public static async Task<Ok<IReadOnlyList<CustomerListItemDto>>> SearchCustomers(ISender sender, string? term)
    {
        return TypedResults.Ok(await sender.Send(new SearchCustomersQuery(term)));
    }

    public static async Task<Ok<CustomerDetailDto>> GetCustomerDetail(ISender sender, int id)
    {
        return TypedResults.Ok(await sender.Send(new GetCustomerDetailQuery(id)));
    }

    public static async Task<Ok<PartySummaryReportDto>> GetCustomerSummaryReport(ISender sender, int id, int? year)
    {
        return TypedResults.Ok(await sender.Send(new GetCustomerSummaryReportQuery(id, year)));
    }

    public static async Task<NoContent> SetCustomerDealer(ISender sender, int id, SetCustomerDealerCommand command)
    {
        await sender.Send(command with { CustomerId = id });
        return TypedResults.NoContent();
    }

    public static async Task<NoContent> UpdateCustomer(ISender sender, int id, UpdateCustomerCommand command)
    {
        await sender.Send(command with { CustomerId = id });
        return TypedResults.NoContent();
    }

    public static async Task<NoContent> DeleteCustomer(ISender sender, int id)
    {
        await sender.Send(new DeleteCustomerCommand(id));
        return TypedResults.NoContent();
    }

    public static async Task<Created<int>> CreateCustomer(ISender sender, CreateCustomerCommand command)
    {
        var id = await sender.Send(command);
        return TypedResults.Created($"/api/Customers/{id}", id);
    }

    public static async Task<Ok<CustomerBalanceDto>> RecordCustomerCollection(ISender sender, int id, RecordCustomerCollectionCommand command)
    {
        return TypedResults.Ok(await sender.Send(command with { CustomerId = id }));
    }

    public static async Task<Ok<CustomerBalanceDto>> RecordCustomerOpeningBalance(ISender sender, int id, RecordCustomerOpeningBalanceCommand command)
    {
        return TypedResults.Ok(await sender.Send(command with { CustomerId = id }));
    }

    [EndpointSummary("Download the card import template")]
    [EndpointDescription("Müşteri Kartı Aktarım Şablonu kolonlarıyla örnek satırlı Excel dosyası.")]
    public static async Task<IResult> GetCustomerImportTemplate(ISender sender, CancellationToken cancellationToken)
    {
        var content = await sender.Send(new GetPartyCardTemplateQuery(false), cancellationToken);
        return Results.File(content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "musteri-karti-aktarim-sablonu.xlsx");
    }

    [EndpointSummary("Import cards from Excel")]
    [EndpointDescription("dryRun=true yalnız satır raporunu döner. Tek satır hatalıysa hiçbir kart yazılmaz.")]
    public static async Task<Results<Ok<PartyCardImportDto>, BadRequest<string>>> ImportCustomerCards(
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
        return TypedResults.Ok(await sender.Send(new ImportPartyCardsCommand(false, memory.ToArray(), dryRun), cancellationToken));
    }
}
