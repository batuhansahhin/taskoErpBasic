using Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;
using Tasko.Application.Sales.Marketplace.Commands.SetMarketplaceOrderStatus;
using Tasko.Application.Sales.Marketplace.Queries.GetMarketplaceOrders;
using Tasko.Domain.Enums;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class MarketplaceOrders : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.OrdersRead));
        groupBuilder.MapGet(GetMarketplaceOrders);
        groupBuilder.MapPost(IngestMarketplaceOrder);
        groupBuilder.MapPatch(SetMarketplaceOrderStatus, "{id:int}/status");
    }

    public static async Task<Ok<IReadOnlyList<MarketplaceOrderListItemDto>>> GetMarketplaceOrders(ISender sender, MarketplaceOrderStatus? status)
    {
        return TypedResults.Ok(await sender.Send(new GetMarketplaceOrdersQuery(status)));
    }

    public static async Task<Created<MarketplaceOrderResultDto>> IngestMarketplaceOrder(ISender sender, IngestMarketplaceOrderCommand command)
    {
        var created = await sender.Send(command);
        return TypedResults.Created($"/api/MarketplaceOrders/{created.Id}", created);
    }

    public static async Task<NoContent> SetMarketplaceOrderStatus(ISender sender, int id, SetMarketplaceOrderStatusCommand command)
    {
        await sender.Send(command with { OrderId = id });
        return TypedResults.NoContent();
    }
}
