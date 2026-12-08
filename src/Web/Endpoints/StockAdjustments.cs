using Tasko.Application.Inventory.StockAdjustments;
using Tasko.Application.Inventory.StockAdjustments.Commands.RecordReturn;
using Tasko.Application.Inventory.StockAdjustments.Commands.RecordStockCount;
using Tasko.Application.Inventory.StockAdjustments.Commands.RecordStockCountBatch;
using Tasko.Application.Inventory.StockAdjustments.Commands.RecordWaste;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class StockAdjustments : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.StockMovements));
        groupBuilder.MapPost(RecordWaste, "waste");
        groupBuilder.MapPost(RecordReturn, "returns");
        groupBuilder.MapPost(RecordStockCount, "counts");
        groupBuilder.MapPost(RecordStockCountBatch, "counts/batch");
    }

    public static async Task<Ok<StockMovementResultDto>> RecordWaste(ISender sender, RecordWasteCommand command)
    {
        return TypedResults.Ok(await sender.Send(command));
    }

    public static async Task<Ok<StockMovementResultDto>> RecordReturn(ISender sender, RecordReturnCommand command)
    {
        return TypedResults.Ok(await sender.Send(command));
    }

    public static async Task<Ok<StockMovementResultDto>> RecordStockCount(ISender sender, RecordStockCountCommand command)
    {
        return TypedResults.Ok(await sender.Send(command));
    }

    public static async Task<Ok<IReadOnlyList<StockMovementResultDto>>> RecordStockCountBatch(ISender sender, RecordStockCountBatchCommand command)
    {
        return TypedResults.Ok(await sender.Send(command));
    }
}
