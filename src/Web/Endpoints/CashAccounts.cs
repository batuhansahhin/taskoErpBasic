using Tasko.Application.Finance.CashAccounts;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class CashAccounts : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.Finance));
        groupBuilder.MapGet(GetCashAccounts);
        groupBuilder.MapGet(GetCashAccountForm, "form");
        groupBuilder.MapPost(CreateCashAccount);
        groupBuilder.MapPut(UpdateCashAccount, "{id:int}");
        groupBuilder.MapDelete(DeleteCashAccount, "{id:int}");
    }

    public static async Task<Ok<IReadOnlyList<CashAccountDto>>> GetCashAccounts(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetCashAccountsQuery()));
    }

    public static async Task<Ok<CashAccountFormDto>> GetCashAccountForm(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetCashAccountFormQuery()));
    }

    public static async Task<Created<CashAccountDto>> CreateCashAccount(ISender sender, SaveCashAccountCommand command)
    {
        var created = await sender.Send(command with { Id = null });
        return TypedResults.Created($"/api/CashAccounts/{created.Id}", created);
    }

    public static async Task<Ok<CashAccountDto>> UpdateCashAccount(ISender sender, int id, SaveCashAccountCommand command)
    {
        return TypedResults.Ok(await sender.Send(command with { Id = id }));
    }

    public static async Task<NoContent> DeleteCashAccount(ISender sender, int id)
    {
        await sender.Send(new DeleteCashAccountCommand(id));
        return TypedResults.NoContent();
    }
}
