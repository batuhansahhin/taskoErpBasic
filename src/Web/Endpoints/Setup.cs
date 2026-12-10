using Tasko.Application.Setup;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

/// <summary>Sprint 10.2: kurulum sihirbazının adım durumu.</summary>
public class Setup : IEndpointGroup
{
    public static string? RoutePrefix => "/api/Setup";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.Admin));
        groupBuilder.MapGet(GetSetupProgress, "progress");
    }

    public static async Task<Ok<SetupProgressDto>> GetSetupProgress(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetSetupProgressQuery()));
    }
}
