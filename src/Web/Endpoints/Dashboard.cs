using Tasko.Application.Dashboard.Queries.GetOwnerDashboard;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class Dashboard : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.Dashboard));
        groupBuilder.MapGet(GetOwnerDashboard);
    }

    public static async Task<Ok<OwnerDashboardDto>> GetOwnerDashboard(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetOwnerDashboardQuery()));
    }
}
