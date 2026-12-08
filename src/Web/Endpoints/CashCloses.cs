using Tasko.Application.Finance.CashCloses.Commands.CloseCashDay;
using Tasko.Application.Finance.CashCloses.Queries.GetCashClose;
using Tasko.Application.Finance.CashCloses.Queries.GetCashCloseHistory;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class CashCloses : IEndpointGroup
{
    public static string? RoutePrefix => "/api/cash-closes";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.Finance));
        groupBuilder.MapGet(GetCashClose);
        groupBuilder.MapGet(GetCashCloseHistory, "history");
        groupBuilder.MapPut(CloseCashDay, "");
    }

    public static async Task<Ok<CashCloseDto>> GetCashClose(ISender sender, DateOnly? date)
    {
        return TypedResults.Ok(await sender.Send(new GetCashCloseQuery(date)));
    }

    public static async Task<Ok<IReadOnlyList<CashCloseDto>>> GetCashCloseHistory(ISender sender, DateOnly? from, DateOnly? to)
    {
        return TypedResults.Ok(await sender.Send(new GetCashCloseHistoryQuery(from, to)));
    }

    public static async Task<Ok<CashCloseDto>> CloseCashDay(ISender sender, CloseCashDayCommand command)
    {
        return TypedResults.Ok(await sender.Send(command));
    }
}
