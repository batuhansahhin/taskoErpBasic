using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Enums;

namespace Tasko.Application.Parties;

/// <summary>Belgeye gelecek cari adresi: müşteride birincil sevk (yoksa fatura), tedarikçide birincil fatura adresi.</summary>
public static class PartyDocumentAddress
{
    public static async Task<string?> ResolveAsync(
        IApplicationDbContext context,
        int companyId,
        int? customerId,
        int? supplierId,
        CancellationToken cancellationToken)
    {
        if (customerId is int customerKey)
        {
            var customer = await context.Customers.AsNoTracking()
                .SingleOrDefaultAsync(card => card.Id == customerKey && card.CompanyId == companyId, cancellationToken);
            return customer?.DocumentAddress(PartyAddressType.Delivery);
        }

        if (supplierId is int supplierKey)
        {
            var supplier = await context.Suppliers.AsNoTracking()
                .SingleOrDefaultAsync(card => card.Id == supplierKey && card.CompanyId == companyId, cancellationToken);
            return supplier?.DocumentAddress(PartyAddressType.Invoice);
        }

        return null;
    }
}
