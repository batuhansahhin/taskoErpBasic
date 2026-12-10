using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Parties.Customers;

/// <summary>
/// Firma başına tek "Perakende Müşteri" sistem kartı. Müşteri seçilmeyen mağaza satışları buraya yazılır;
/// nakit ve kartlı satışta cari aynı anda kapanır. Kart silinemez ve pasife alınamaz.
/// </summary>
internal static class RetailCustomer
{
    public const string Name = "Perakende Müşteri";

    public const string LockedMessage = "Perakende Müşteri sistem kartıdır; silinemez ve pasife alınamaz.";

    /// <summary>Kartı bulur, yoksa ekler (kaydetmez; çağıran kaydeder).</summary>
    public static async Task<Customer> EnsureAsync(IApplicationDbContext context, int companyId, CancellationToken cancellationToken)
    {
        var existing = await context.Customers
            .SingleOrDefaultAsync(card => card.CompanyId == companyId && card.IsRetailDefault, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var local = context.Customers.Local.SingleOrDefault(card => card.CompanyId == companyId && card.IsRetailDefault);
        if (local is not null)
        {
            return local;
        }

        var customer = new Customer
        {
            CompanyId = companyId,
            Code = await PartyNumbers.NextAsync(context, companyId, "Customer", cancellationToken),
            Name = Name,
            Title = Name,
            PartyKind = PartyKind.Person,
            UsedOnInvoice = false,
            IsRetailDefault = true,
            Note = "Sistem kartı: müşteri seçilmeyen mağaza satışları."
        };
        context.Customers.Add(customer);
        return customer;
    }
}
