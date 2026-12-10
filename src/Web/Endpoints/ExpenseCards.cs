using Tasko.Application.Finance.ExpenseCards;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class ExpenseCards : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.Finance));

        groupBuilder.MapGet(GetExpenseCards);
        groupBuilder.MapGet(GetExpenseCardForm, "form");
        groupBuilder.MapPost(CreateExpenseCard);
        groupBuilder.MapPut(UpdateExpenseCard, "{id:int}");
        groupBuilder.MapDelete(DeleteExpenseCard, "{id:int}");
    }

    [EndpointSummary("List expense cards")]
    public static async Task<Ok<IReadOnlyList<ExpenseCardDto>>> GetExpenseCards(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetExpenseCardsQuery()));
    }

    [EndpointSummary("Defaults for a new expense card")]
    public static async Task<Ok<ExpenseCardFormDto>> GetExpenseCardForm(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetExpenseCardFormQuery()));
    }

    [EndpointSummary("Create an expense card")]
    public static async Task<Created<ExpenseCardDto>> CreateExpenseCard(ISender sender, SaveExpenseCardCommand command)
    {
        var card = await sender.Send(command with { Id = null });
        return TypedResults.Created($"/api/ExpenseCards/{card.Id}", card);
    }

    [EndpointSummary("Update an expense card")]
    public static async Task<Ok<ExpenseCardDto>> UpdateExpenseCard(ISender sender, int id, SaveExpenseCardCommand command)
    {
        return TypedResults.Ok(await sender.Send(command with { Id = id }));
    }

    [EndpointSummary("Delete an unused expense card")]
    public static async Task<NoContent> DeleteExpenseCard(ISender sender, int id)
    {
        await sender.Send(new DeleteExpenseCardCommand(id));
        return TypedResults.NoContent();
    }
}
