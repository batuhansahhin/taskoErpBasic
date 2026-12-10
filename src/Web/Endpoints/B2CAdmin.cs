using Tasko.Application.Sales.Storefront.Carriers;
using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Sales.Storefront.Commands.BulkUpdateB2CCatalog;
using Tasko.Application.Sales.Storefront.Commands.ConfirmB2CTransfer;
using Tasko.Application.Sales.Storefront.Commands.CreateB2CCoupon;
using Tasko.Application.Sales.Storefront.Commands.ImportB2CCatalogExcel;
using Tasko.Application.Sales.Storefront.Commands.ResolveB2CReturnRequest;
using Tasko.Application.Sales.Storefront.Commands.SaveB2CCatalogItem;
using Tasko.Application.Sales.Storefront.Commands.ManageB2CIntegration;
using Tasko.Application.Sales.Storefront.Commands.ManageB2CSystemParameters;
using Tasko.Application.Sales.Storefront.Commands.PreviewB2CIntegrationQuery;
using Tasko.Application.Sales.Storefront.Commands.SaveB2CStorefrontCategory;
using Tasko.Application.Sales.Storefront.Commands.UpdateB2CSettings;
using Tasko.Application.Sales.Storefront.Queries.ExportB2CCatalogExcel;
using Tasko.Application.Sales.Storefront.Queries.GetB2CCatalog;
using Tasko.Application.Sales.Storefront.Queries.GetB2CCoupons;
using Tasko.Application.Sales.Storefront.Queries.GetB2CCustomers;
using Tasko.Application.Sales.Storefront.Queries.GetB2CIntegrationSchemaInfo;
using Tasko.Application.Sales.Storefront.Queries.GetB2COrders;
using Tasko.Application.Sales.Storefront.Queries.GetB2CStorefrontCategories;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Tasko.Web.Endpoints;

public class B2CAdmin : IEndpointGroup
{
    public static string? RoutePrefix => "/api/B2CAdmin";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.Channels));
        groupBuilder.MapGet(GetB2CSettings, "settings");
        groupBuilder.MapPut(UpdateB2CSettings, "settings");
        groupBuilder.MapPost(UploadB2CLogo, "settings/logo");
        groupBuilder.MapGet(GetB2CCatalog, "catalog");
        groupBuilder.MapPut(SaveB2CCatalogItem, "catalog/{id:int}");
        groupBuilder.MapPost(BulkUpdateB2CCatalog, "products/bulk-update");
        groupBuilder.MapGet(ExportB2CCatalogExcel, "products/export-excel");
        groupBuilder.MapPost(ImportB2CCatalogExcel, "products/import-excel").DisableAntiforgery();
        groupBuilder.MapGet(GetB2CStorefrontCategories, "categories");
        groupBuilder.MapPut(SaveB2CStorefrontCategory, "categories/{id:int}");
        groupBuilder.MapGet(GetB2CCustomers, "customers");
        groupBuilder.MapGet(GetB2COrders, "orders");
        groupBuilder.MapPost(ConfirmB2CTransfer, "orders/{id:int}/transfer");
        groupBuilder.MapPut(SetB2COrderCarrier, "orders/{id:int}/carrier");
        groupBuilder.MapGet(GetCarriers, "carriers");
        groupBuilder.MapPost(CreateCarrier, "carriers");
        groupBuilder.MapPut(UpdateCarrier, "carriers/{id:int}");
        groupBuilder.MapPost(ResolveB2CReturnRequest, "orders/{id:int}/return-resolve");
        groupBuilder.MapGet(GetB2CCoupons, "coupons");
        groupBuilder.MapPost(CreateB2CCoupon, "coupons");
        groupBuilder.MapPut(SetB2CCouponActive, "coupons/{id:int}");
        groupBuilder.MapGet(GetB2CIntegration, "integration");
        groupBuilder.MapPut(UpdateB2CIntegration, "integration");
        groupBuilder.MapGet(GetB2CIntegrationLogs, "integration/logs");
        groupBuilder.MapGet(GetB2CIntegrationSchema, "integration/schema-info");
        groupBuilder.MapGet(GetB2CSystemParameters, "system-parameters");
        groupBuilder.MapPut(UpdateB2CSystemParameters, "system-parameters");
        groupBuilder.MapPost(PreviewB2CIntegrationQuery, "integration-queries/preview");
    }

    public static async Task<Ok<IReadOnlyList<CarrierDto>>> GetCarriers(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetCarriersQuery()));
    }

    public static async Task<Created<CarrierDto>> CreateCarrier(ISender sender, SaveCarrierCommand command)
    {
        var created = await sender.Send(command with { Id = null });
        return TypedResults.Created($"/api/B2CAdmin/carriers/{created.Id}", created);
    }

    public static async Task<Ok<CarrierDto>> UpdateCarrier(ISender sender, int id, SaveCarrierCommand command)
    {
        return TypedResults.Ok(await sender.Send(command with { Id = id }));
    }

    public record SetCarrierRequest(int CarrierId);

    public static async Task<NoContent> SetB2COrderCarrier(ISender sender, int id, SetCarrierRequest request)
    {
        await sender.Send(new SetB2COrderCarrierCommand(id, request.CarrierId));
        return TypedResults.NoContent();
    }

    public static async Task<Ok<B2CSystemParametersDto>> GetB2CSystemParameters(ISender sender)
        => TypedResults.Ok(await sender.Send(new GetB2CSystemParametersQuery()));

    public static async Task<Ok<B2CSystemParametersDto>> UpdateB2CSystemParameters(ISender sender, UpdateB2CSystemParametersCommand command)
        => TypedResults.Ok(await sender.Send(command));

    public static async Task<Ok<B2CIntegrationQueryPreviewDto>> PreviewB2CIntegrationQuery(
        ISender sender,
        PreviewB2CIntegrationQueryCommand command)
        => TypedResults.Ok(await sender.Send(command));

    public static async Task<Ok<B2CIntegrationDto>> GetB2CIntegration(ISender sender)
        => TypedResults.Ok(await sender.Send(new GetB2CIntegrationQuery()));

    public static async Task<Ok<B2CIntegrationDto>> UpdateB2CIntegration(ISender sender, UpdateB2CIntegrationCommand command)
        => TypedResults.Ok(await sender.Send(command));

    public static async Task<Ok<IReadOnlyList<B2CIntegrationLogDto>>> GetB2CIntegrationLogs(ISender sender)
        => TypedResults.Ok(await sender.Send(new GetB2CIntegrationLogsQuery()));

    public static async Task<Ok<B2CIntegrationSchemaInfoDto>> GetB2CIntegrationSchema(ISender sender)
        => TypedResults.Ok(await sender.Send(new GetB2CIntegrationSchemaInfoQuery()));

    public static async Task<Ok<B2CSettingsDto>> GetB2CSettings(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetB2CSettingsQuery()));
    }

    public static async Task<Ok<B2CSettingsDto>> UpdateB2CSettings(ISender sender, UpdateB2CSettingsCommand command)
    {
        return TypedResults.Ok(await sender.Send(command));
    }

    public static async Task<Results<Ok<B2CSettingsDto>, BadRequest<string>>> UploadB2CLogo(
        ISender sender,
        IApplicationDbContext context,
        IWebHostEnvironment environment,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        var url = await SaveLogoFileAsync(file, environment, cancellationToken);
        if (url is null)
        {
            return TypedResults.BadRequest("Geçerli bir görsel yükleyin (jpg, png, webp, gif; max 5MB).");
        }

        var companyId = await CompanyScope.RequireIdAsync(context, cancellationToken);
        var company = await context.Companies.SingleAsync(item => item.Id == companyId, cancellationToken);
        company.LogoUrl = url;
        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.Ok(await sender.Send(new GetB2CSettingsQuery()));
    }

    public static async Task<Ok<IReadOnlyList<B2CCatalogItemDto>>> GetB2CCatalog(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetB2CCatalogQuery()));
    }

    public static async Task<NoContent> SaveB2CCatalogItem(ISender sender, int id, SaveB2CCatalogItemCommand command)
    {
        await sender.Send(command with { StockCardId = id });
        return TypedResults.NoContent();
    }

    public static async Task<Ok<BulkUpdateB2CCatalogResult>> BulkUpdateB2CCatalog(ISender sender, BulkUpdateB2CCatalogCommand command)
    {
        return TypedResults.Ok(await sender.Send(command));
    }

    public static async Task<IResult> ExportB2CCatalogExcel(ISender sender)
    {
        var file = await sender.Send(new ExportB2CCatalogExcelQuery());
        return Results.File(file.Content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", file.FileName);
    }

    public static async Task<Results<Ok<ImportB2CCatalogExcelResult>, BadRequest<ProblemDetails>>> ImportB2CCatalogExcel(
        ISender sender,
        HttpRequest request,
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
        return TypedResults.Ok(await sender.Send(new ImportB2CCatalogExcelCommand(memory.ToArray()), cancellationToken));
    }

    public static async Task<Ok<IReadOnlyList<B2CStorefrontCategoryDto>>> GetB2CStorefrontCategories(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetB2CStorefrontCategoriesQuery()));
    }

    public static async Task<Ok<B2CStorefrontCategoryDto>> SaveB2CStorefrontCategory(ISender sender, int id, SaveB2CStorefrontCategoryCommand command)
    {
        return TypedResults.Ok(await sender.Send(command with { Id = id }));
    }

    public static async Task<Ok<B2CCustomersSummaryDto>> GetB2CCustomers(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetB2CCustomersQuery()));
    }

    public static async Task<Ok<IReadOnlyList<B2COrderDto>>> GetB2COrders(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetB2COrdersQuery()));
    }

    public static async Task<Ok<IReadOnlyList<B2CCouponDto>>> GetB2CCoupons(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetB2CCouponsQuery()));
    }

    public static async Task<Created<B2CCouponDto>> CreateB2CCoupon(ISender sender, CreateB2CCouponCommand command)
    {
        var created = await sender.Send(command);
        return TypedResults.Created($"/api/B2CAdmin/coupons/{created.Id}", created);
    }

    public static async Task<Ok<B2CCouponDto>> SetB2CCouponActive(ISender sender, int id, SetB2CCouponActiveCommand command)
    {
        return TypedResults.Ok(await sender.Send(command with { Id = id }));
    }

    public static async Task<NoContent> ConfirmB2CTransfer(ISender sender, int id)
    {
        await sender.Send(new ConfirmB2CTransferCommand(id));
        return TypedResults.NoContent();
    }

    public static async Task<Ok<B2COrderDto>> ResolveB2CReturnRequest(ISender sender, int id)
    {
        return TypedResults.Ok(await sender.Send(new ResolveB2CReturnRequestCommand(id)));
    }

    private static async Task<string?> SaveLogoFileAsync(IFormFile file, IWebHostEnvironment environment, CancellationToken cancellationToken)
    {
        if (file.Length is <= 0 or > 5 * 1024 * 1024)
        {
            return null;
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (extension is not ".jpg" and not ".jpeg" and not ".png" and not ".webp" and not ".gif")
        {
            return null;
        }

        await using var source = file.OpenReadStream();
        var header = new byte[12];
        var read = await source.ReadAsync(header.AsMemory(0, header.Length), cancellationToken);
        if (!LooksLikeImage(header.AsSpan(0, read), extension))
        {
            return null;
        }

        var root = environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot");
        var folder = Path.Combine(root, "uploads", "brand");
        Directory.CreateDirectory(folder);
        var name = $"{Guid.NewGuid():N}{extension}";
        var path = Path.Combine(folder, name);
        await using var target = File.Create(path);
        target.Write(header, 0, read);
        await source.CopyToAsync(target, cancellationToken);
        return $"/uploads/brand/{name}";
    }

    private static bool LooksLikeImage(ReadOnlySpan<byte> header, string extension)
    {
        if (extension is ".jpg" or ".jpeg")
        {
            return header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
        }

        if (extension == ".png")
        {
            return header.Length >= 4 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47;
        }

        if (extension == ".gif")
        {
            return header.Length >= 3 && header[0] == (byte)'G' && header[1] == (byte)'I' && header[2] == (byte)'F';
        }

        return header.Length >= 12
            && header[0] == (byte)'R' && header[1] == (byte)'I' && header[2] == (byte)'F' && header[3] == (byte)'F'
            && header[8] == (byte)'W' && header[9] == (byte)'E' && header[10] == (byte)'B' && header[11] == (byte)'P';
    }
}
