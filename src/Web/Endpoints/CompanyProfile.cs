using Tasko.Application.Numbering.Commands.UpdateCompanyProfile;
using Tasko.Application.Numbering.Queries.GetCompanyProfile;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class CompanyProfile : IEndpointGroup
{
    public static string? RoutePrefix => "/api/Company";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.Admin));
        groupBuilder.MapGet(GetCompanyProfile);
        groupBuilder.MapPut(UpdateCompanyProfile, "");
    }

    public static async Task<Ok<CompanyProfileDto>> GetCompanyProfile(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetCompanyProfileQuery()));
    }

    public static async Task<Ok<CompanyProfileDto>> UpdateCompanyProfile(ISender sender, UpdateCompanyProfileCommand command)
    {
        return TypedResults.Ok(await sender.Send(command));
    }
}
