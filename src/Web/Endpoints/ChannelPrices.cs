using Tasko.Application.Sales.ChannelPrices.Commands.PreviewChannelPrices;
using Tasko.Application.Sales.ChannelPrices.Commands.SaveChannelPrices;
using Tasko.Application.Sales.ChannelPrices.Queries.GetChannelPrices;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class ChannelPrices : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.Channels));
        groupBuilder.MapGet(GetChannelPrices);
        groupBuilder.MapPost(PreviewChannelPrices, "preview");
        groupBuilder.MapPut(SaveChannelPrices, "");
    }

    public static async Task<Ok<ChannelPriceListDto>> GetChannelPrices(ISender sender, int stockCardId)
    {
        return TypedResults.Ok(await sender.Send(new GetChannelPricesQuery(stockCardId)));
    }

    public static async Task<Ok<IReadOnlyList<ChannelPriceRowDto>>> PreviewChannelPrices(ISender sender, PreviewChannelPricesCommand command)
    {
        return TypedResults.Ok(await sender.Send(command));
    }

    public static async Task<NoContent> SaveChannelPrices(ISender sender, SaveChannelPricesCommand command)
    {
        await sender.Send(command);
        return TypedResults.NoContent();
    }
}
