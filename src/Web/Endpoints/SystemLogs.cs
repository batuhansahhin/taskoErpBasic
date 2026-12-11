using Tasko.Application.SystemLogs;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

/// <summary>Sistem kayıtları: hata/uyarı listesi ve işlem geçmişi (yalnız Yönetici).</summary>
public class SystemLogs : IEndpointGroup
{
    public static string? RoutePrefix => "/api/system-logs";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.Admin));
        groupBuilder.MapGet(GetSystemLogs);
        groupBuilder.MapGet(ListAuditOperations, "audit");
        groupBuilder.MapGet(GetAuditOperation, "audit/{correlationId}");
    }

    public static async Task<Ok<SystemLogPageDto>> GetSystemLogs(
        ISender sender,
        string? level,
        string? search,
        string? userId,
        int? statusCode,
        string? source,
        DateOnly? dateFrom,
        DateOnly? dateTo,
        int page = 1,
        int pageSize = 25) =>
        TypedResults.Ok(await sender.Send(new GetSystemLogsQuery
        {
            Level = level,
            Search = search,
            UserId = userId,
            StatusCode = statusCode,
            Source = source,
            DateFrom = dateFrom,
            DateTo = dateTo,
            Page = page,
            PageSize = pageSize
        }));

    public static async Task<Ok<AuditOperationPageDto>> ListAuditOperations(
        ISender sender,
        string? search,
        string? userId,
        string? module,
        string? action,
        DateOnly? dateFrom,
        DateOnly? dateTo,
        int page = 1,
        int pageSize = 25) =>
        TypedResults.Ok(await sender.Send(new ListAuditOperationsQuery
        {
            Search = search,
            UserId = userId,
            Module = module,
            Action = action,
            DateFrom = dateFrom,
            DateTo = dateTo,
            Page = page,
            PageSize = pageSize
        }));

    public static async Task<Ok<AuditOperationDetailDto>> GetAuditOperation(ISender sender, string correlationId) =>
        TypedResults.Ok(await sender.Send(new GetAuditOperationQuery(correlationId)));
}

/// <summary>Tarayıcıda yapılan dışa aktarımları işlem geçmişine yazar (tüm personel).</summary>
public class Exports : IEndpointGroup
{
    public static string? RoutePrefix => "/api/exports";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.AllStaff));
        groupBuilder.MapPost(RecordExport);
    }

    public static async Task<NoContent> RecordExport(ISender sender, RecordExportCommand command)
    {
        await sender.Send(command);
        return TypedResults.NoContent();
    }
}
