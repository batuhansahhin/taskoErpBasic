using Tasko.Application.Sales.Campaigns.Commands.DeleteCampaign;
using Tasko.Application.Sales.Campaigns.Commands.SaveCampaign;
using Tasko.Application.Sales.Campaigns.Queries.GetCampaignHelpers;
using Tasko.Application.Sales.Campaigns.Queries.GetCampaigns;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class Campaigns : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.Channels));
        groupBuilder.MapGet(GetCampaigns);
        groupBuilder.MapGet(GetCampaign, "{id:int}");
        groupBuilder.MapPost(CreateCampaign);
        groupBuilder.MapPut(UpdateCampaign, "{id:int}");
        groupBuilder.MapDelete(DeleteCampaign, "{id:int}");
        groupBuilder.MapGet(GetSlowMovingProducts, "helpers/slow-moving");
        groupBuilder.MapGet(GetNewArrivalProducts, "helpers/new-arrivals");
    }

    public static async Task<Ok<IReadOnlyList<CampaignDto>>> GetCampaigns(ISender sender)
        => TypedResults.Ok(await sender.Send(new GetCampaignsQuery()));

    public static async Task<Ok<CampaignDto>> GetCampaign(ISender sender, int id)
        => TypedResults.Ok(await sender.Send(new GetCampaignQuery(id)));

    public static async Task<Created<CampaignDto>> CreateCampaign(ISender sender, SaveCampaignCommand command)
    {
        var created = await sender.Send(command with { Id = null });
        return TypedResults.Created($"/api/Campaigns/{created.Id}", created);
    }

    public static async Task<Ok<CampaignDto>> UpdateCampaign(ISender sender, int id, SaveCampaignCommand command)
        => TypedResults.Ok(await sender.Send(command with { Id = id }));

    public static async Task<NoContent> DeleteCampaign(ISender sender, int id)
    {
        await sender.Send(new DeleteCampaignCommand(id));
        return TypedResults.NoContent();
    }

    public static async Task<Ok<IReadOnlyList<CampaignHelperProductDto>>> GetSlowMovingProducts(ISender sender, decimal minStock = 10m)
        => TypedResults.Ok(await sender.Send(new GetSlowMovingProductsQuery(minStock)));

    public static async Task<Ok<IReadOnlyList<CampaignHelperProductDto>>> GetNewArrivalProducts(ISender sender, int days = 15)
        => TypedResults.Ok(await sender.Send(new GetNewArrivalProductsQuery(days)));
}
