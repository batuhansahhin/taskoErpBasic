using Tasko.Application.Parties;
using Tasko.Application.Parties.Suppliers.Commands.CreateSupplier;
using Tasko.Application.Parties.Suppliers.Commands.DeleteSupplier;
using Tasko.Application.Parties.Suppliers.Commands.RecordSupplierOpeningBalance;
using Tasko.Application.Parties.Suppliers.Commands.RecordSupplierPayment;
using Tasko.Application.Parties.Suppliers.Commands.UpdateSupplier;
using Tasko.Application.Parties.Suppliers.Queries.GetSupplierDetail;
using Tasko.Application.Parties.Suppliers.Queries.GetSupplierForm;
using Tasko.Application.Parties.Suppliers.Queries.GetSuppliers;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class Suppliers : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.PartiesRead));
        groupBuilder.MapGet(GetSuppliers);
        groupBuilder.MapGet(GetSupplierForm, "form");
        groupBuilder.MapGet(GetSupplierDetail, "{id:int}");
        groupBuilder.MapPost(CreateSupplier);
        groupBuilder.MapPut(UpdateSupplier, "{id:int}");
        groupBuilder.MapDelete(DeleteSupplier, "{id:int}");
        groupBuilder.MapPost(RecordSupplierPayment, "{id:int}/payments");
        groupBuilder.MapPost(RecordSupplierOpeningBalance, "{id:int}/opening-balance");
    }

    public static async Task<Ok<IReadOnlyList<SupplierListItemDto>>> GetSuppliers(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetSuppliersQuery()));
    }

    public static async Task<Ok<PartyFormDto>> GetSupplierForm(ISender sender)
    {
        return TypedResults.Ok(await sender.Send(new GetSupplierFormQuery()));
    }

    public static async Task<Ok<SupplierDetailDto>> GetSupplierDetail(ISender sender, int id)
    {
        return TypedResults.Ok(await sender.Send(new GetSupplierDetailQuery(id)));
    }

    public static async Task<NoContent> UpdateSupplier(ISender sender, int id, UpdateSupplierCommand command)
    {
        await sender.Send(command with { SupplierId = id });
        return TypedResults.NoContent();
    }

    public static async Task<NoContent> DeleteSupplier(ISender sender, int id)
    {
        await sender.Send(new DeleteSupplierCommand(id));
        return TypedResults.NoContent();
    }

    public static async Task<Created<int>> CreateSupplier(ISender sender, CreateSupplierCommand command)
    {
        var id = await sender.Send(command);
        return TypedResults.Created($"/api/Suppliers/{id}", id);
    }

    public static async Task<Ok<SupplierBalanceDto>> RecordSupplierPayment(ISender sender, int id, RecordSupplierPaymentCommand command)
    {
        return TypedResults.Ok(await sender.Send(command with { SupplierId = id }));
    }

    public static async Task<Ok<SupplierBalanceDto>> RecordSupplierOpeningBalance(ISender sender, int id, RecordSupplierOpeningBalanceCommand command)
    {
        return TypedResults.Ok(await sender.Send(command with { SupplierId = id }));
    }
}
