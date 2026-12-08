using Tasko.Application.Sales.Marketplace.Queries.GetIntegrationLogs;
using Tasko.Domain.Enums;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class IntegrationLogs : IEndpointGroup
{
    public static string? RoutePrefix => "/api/integration-logs";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.Channels));
        groupBuilder.MapGet(GetIntegrationLogs);
    }

    public static async Task<Ok<IReadOnlyList<IntegrationLogDto>>> GetIntegrationLogs(
        ISender sender,
        SalesChannel? channel,
        int? credentialId,
        bool? succeeded,
        DateOnly? date,
        int? take)
    {
        return TypedResults.Ok(await sender.Send(new GetIntegrationLogsQuery(channel, credentialId, succeeded, date, take)));
    }
}
