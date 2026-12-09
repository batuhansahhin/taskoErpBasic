using Tasko.Application.Finance.BankAccounts;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class BankAccounts : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.Finance));
        groupBuilder.MapGet(GetBankAccounts);
        groupBuilder.MapGet(GetBankAccountForm, "form");
        groupBuilder.MapPost(CreateBankAccount);
        groupBuilder.MapPut(UpdateBankAccount, "{id:int}");
        groupBuilder.MapDelete(DeleteBankAccount, "{id:int}");
    }

    public static async Task<Ok<IReadOnlyList<BankAccountDto>>> GetBankAccounts(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetBankAccountsQuery()));
    }

    public static async Task<Ok<BankAccountFormDto>> GetBankAccountForm(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetBankAccountFormQuery()));
    }

    public static async Task<Created<BankAccountDto>> CreateBankAccount(ISender sender, SaveBankAccountCommand command)
    {
        var created = await sender.Send(command with { Id = null });
        return TypedResults.Created($"/api/BankAccounts/{created.Id}", created);
    }

    public static async Task<Ok<BankAccountDto>> UpdateBankAccount(ISender sender, int id, SaveBankAccountCommand command)
    {
        return TypedResults.Ok(await sender.Send(command with { Id = id }));
    }

    public static async Task<NoContent> DeleteBankAccount(ISender sender, int id)
    {
        await sender.Send(new DeleteBankAccountCommand(id));
        return TypedResults.NoContent();
    }
}
