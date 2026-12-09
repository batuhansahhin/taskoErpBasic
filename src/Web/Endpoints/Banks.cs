using Tasko.Application.Finance.Banks;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class Banks : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.Finance));
        groupBuilder.MapGet(GetBanks);
        groupBuilder.MapGet(GetBankForm, "form");
        groupBuilder.MapPost(CreateBank);
        groupBuilder.MapPost(ImportDefaultBanks, "import-defaults");
        groupBuilder.MapPut(UpdateBank, "{id:int}");
        groupBuilder.MapDelete(DeleteBank, "{id:int}");
    }

    public static async Task<Ok<IReadOnlyList<BankDto>>> GetBanks(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetBanksQuery()));
    }

    public static async Task<Ok<BankFormDto>> GetBankForm(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetBankFormQuery()));
    }

    public static async Task<Created<BankDto>> CreateBank(ISender sender, SaveBankCommand command)
    {
        var created = await sender.Send(command with { Id = null });
        return TypedResults.Created($"/api/Banks/{created.Id}", created);
    }

    public static async Task<Ok<ImportBanksResultDto>> ImportDefaultBanks(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new ImportDefaultBanksCommand()));
    }

    public static async Task<Ok<BankDto>> UpdateBank(ISender sender, int id, SaveBankCommand command)
    {
        return TypedResults.Ok(await sender.Send(command with { Id = id }));
    }

    public static async Task<NoContent> DeleteBank(ISender sender, int id)
    {
        await sender.Send(new DeleteBankCommand(id));
        return TypedResults.NoContent();
    }
}
