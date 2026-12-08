using Tasko.Application.Common.Interfaces;
using Tasko.Application.Sales.Marketplace.Commands.DeleteMarketplaceCredential;
using Tasko.Application.Sales.Marketplace.Commands.SyncMarketplaceChannel;
using Tasko.Application.Sales.Marketplace.Commands.TestMarketplaceConnection;
using Tasko.Application.Sales.Marketplace.Commands.UpsertMarketplaceCredential;
using Tasko.Application.Sales.Marketplace.Queries.GetMarketplaceCredentials;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class MarketplaceCredentials : IEndpointGroup
{
    public static string? RoutePrefix => "/api/marketplace-credentials";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.Channels));
        groupBuilder.MapGet(GetMarketplaceCredentials);
        groupBuilder.MapPost(CreateMarketplaceCredential);
        groupBuilder.MapPut(UpdateMarketplaceCredential, "{id}");
        groupBuilder.MapDelete(DeleteMarketplaceCredential, "{id}");
        groupBuilder.MapPost(TestMarketplaceCredential, "{id}/test");
        groupBuilder.MapPost(SyncMarketplaceCredential, "{id}/sync-now");
    }

    public static async Task<Ok<IReadOnlyList<MarketplaceCredentialDto>>> GetMarketplaceCredentials(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetMarketplaceCredentialsQuery()));
    }

    public static async Task<Ok<int>> CreateMarketplaceCredential(ISender sender, UpsertMarketplaceCredentialCommand command)
    {
        return TypedResults.Ok(await sender.Send(command with { Id = 0 }));
    }

    public static async Task<Ok<int>> UpdateMarketplaceCredential(ISender sender, int id, UpsertMarketplaceCredentialCommand command)
    {
        return TypedResults.Ok(await sender.Send(command with { Id = id }));
    }

    public static async Task<NoContent> DeleteMarketplaceCredential(ISender sender, int id)
    {
        await sender.Send(new DeleteMarketplaceCredentialCommand(id));
        return TypedResults.NoContent();
    }

    public static async Task<Ok<MarketplaceConnectionResult>> TestMarketplaceCredential(ISender sender, int id)
    {
        return TypedResults.Ok(await sender.Send(new TestMarketplaceConnectionCommand(id)));
    }

    public static async Task<Ok<MarketplaceSyncResult>> SyncMarketplaceCredential(ISender sender, int id)
    {
        return TypedResults.Ok(await sender.Send(new SyncMarketplaceChannelCommand(id)));
    }
}
