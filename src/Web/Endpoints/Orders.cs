using Tasko.Application.Sales.Orders.Commands.CreateManualOrder;
using Tasko.Application.Sales.Orders.Commands.ImportOrdersExcel;
using Tasko.Application.Sales.Orders.Queries.ExportOrdersExcel;
using Tasko.Application.Sales.Orders.Queries.GetOrderAvailability;
using Tasko.Application.Sales.Orders.Queries.GetOrderExcelTemplate;
using Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;
using Tasko.Domain.Enums;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Tasko.Web.Endpoints;

public class Orders : IEndpointGroup
{
    public static string? RoutePrefix => "/api/orders";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.OrdersRead));
        groupBuilder.MapGet(GetOrderAvailability, "availability");
        groupBuilder.MapPost(CreateManualOrder);
        groupBuilder.MapGet(GetOrderExcelTemplate, "excel-template");
        groupBuilder.MapPost(ImportOrdersExcel, "import-excel").DisableAntiforgery();
        groupBuilder.MapGet(ExportOrdersExcel, "export-excel");
    }

    public static async Task<Ok<IReadOnlyList<OrderAvailabilityDto>>> GetOrderAvailability(ISender sender, string? search)
    {
        return TypedResults.Ok(await sender.Send(new GetOrderAvailabilityQuery(search)));
    }

    public static async Task<Created<MarketplaceOrderResultDto>> CreateManualOrder(ISender sender, CreateManualOrderCommand command)
    {
        var created = await sender.Send(command);
        return TypedResults.Created($"/api/orders/{created.Id}", created);
    }

    public static async Task<IResult> GetOrderExcelTemplate(ISender sender)
    {
        var file = await sender.Send(new GetOrderExcelTemplateQuery());
        return Results.File(file.Content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", file.FileName);
    }

    public static async Task<Results<Ok<IReadOnlyList<OrderImportRowDto>>, BadRequest<ProblemDetails>>> ImportOrdersExcel(
        ISender sender,
        HttpRequest request,
        bool dryRun = true,
        CancellationToken cancellationToken = default)
    {
        if (!request.HasFormContentType)
        {
            return TypedResults.BadRequest(new ProblemDetails { Title = "Excel dosyası gerekli." });
        }

        var form = await request.ReadFormAsync(cancellationToken);
        var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
        if (file is null || file.Length == 0)
        {
            return TypedResults.BadRequest(new ProblemDetails { Title = "Excel dosyası gerekli." });
        }

        await using var stream = file.OpenReadStream();
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory, cancellationToken);
        var rows = await sender.Send(new ImportOrdersExcelCommand(memory.ToArray(), dryRun), cancellationToken);
        return TypedResults.Ok(rows);
    }

    public static async Task<IResult> ExportOrdersExcel(ISender sender, MarketplaceOrderStatus? status)
    {
        var file = await sender.Send(new ExportOrdersExcelQuery(status));
        return Results.File(file.Content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", file.FileName);
    }
}
