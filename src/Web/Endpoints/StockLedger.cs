using Tasko.Application.Inventory.StockAdjustments.Queries.GetStockLedger;
using Tasko.Domain.Enums;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class StockLedger : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.StockReports));
        groupBuilder.MapGet(GetStockLedger);
    }

    public static async Task<Ok<StockLedgerPageDto>> GetStockLedger(
        ISender sender,
        DateOnly? from,
        DateOnly? to,
        StockDocumentType? documentType,
        SalesChannel? channel,
        int? warehouseId,
        string? search,
        int page = 1,
        int pageSize = 50)
    {
        var result = await sender.Send(new GetStockLedgerQuery
        {
            From = from,
            To = to,
            DocumentType = documentType,
            Channel = channel,
            WarehouseId = warehouseId,
            Search = search,
            Page = page,
            PageSize = pageSize
        });

        return TypedResults.Ok(result);
    }
}
