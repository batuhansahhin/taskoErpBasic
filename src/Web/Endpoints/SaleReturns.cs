using Tasko.Application.Sales.Returns;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

/// <summary>Sprint 9.1: satış belgesine bağlı iade (mağaza, vitrin, pazaryeri).</summary>
public class SaleReturns : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.StockMovements));
        groupBuilder.MapGet(GetReturnableSales, "sales");
        groupBuilder.MapGet(GetSaleReturnSource, "sales/{saleDocumentId}");
        groupBuilder.MapPost(CreateSaleReturn);
    }

    public static async Task<Ok<IReadOnlyList<ReturnableSaleDto>>> GetReturnableSales(ISender sender, string? search)
    {
        return TypedResults.Ok(await sender.Send(new GetReturnableSalesQuery(search)));
    }

    public static async Task<Ok<SaleReturnSourceDto>> GetSaleReturnSource(ISender sender, int saleDocumentId)
    {
        return TypedResults.Ok(await sender.Send(new GetSaleReturnSourceQuery(saleDocumentId)));
    }

    public static async Task<Ok<SaleReturnResultDto>> CreateSaleReturn(ISender sender, CreateSaleReturnCommand command)
    {
        return TypedResults.Ok(await sender.Send(command));
    }
}
