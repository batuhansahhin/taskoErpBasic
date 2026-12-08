using Tasko.Application.Common.Interfaces;

namespace Tasko.Application.Parties.Suppliers;

internal static class SupplierCardLock
{
    public static async Task<bool> HasMovementAsync(IApplicationDbContext context, int companyId, int supplierId, CancellationToken cancellationToken)
    {
        if (await context.StockDocuments.AnyAsync(
                document => document.CompanyId == companyId && document.SupplierId == supplierId,
                cancellationToken))
        {
            return true;
        }

        return await context.SupplierLedgerEntries.AnyAsync(
            entry => entry.CompanyId == companyId && entry.SupplierId == supplierId,
            cancellationToken);
    }
}
