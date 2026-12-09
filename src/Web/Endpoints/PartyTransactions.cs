using Tasko.Application.Parties.Transactions;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

/// <summary>Cari Hareket Listesi: müşteri ve tedarikçi defterleri tek listede (salt okunur).</summary>
public class PartyTransactions : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.PartiesRead));
        groupBuilder.MapGet(GetPartyTransactions);
    }

    [EndpointSummary("List customer and supplier ledger movements")]
    [EndpointDescription("Varsayılan aralık yıl başından bugüne; en fazla 1 yıl. party=Customer|Supplier verilmezse ikisi birlikte.")]
    public static async Task<Ok<IReadOnlyList<PartyTransactionDto>>> GetPartyTransactions(
        ISender sender,
        DateOnly? dateFrom,
        DateOnly? dateTo,
        PartyTransactionParty? party)
    {
        return TypedResults.Ok(await sender.Send(new GetPartyTransactionsQuery(dateFrom, dateTo, party)));
    }
}
