using Tasko.Application.Common.Interfaces;

namespace Tasko.Application.Parties;

internal static class SupplierBalances
{
    public static async Task<decimal> OfAsync(
        IApplicationDbContext context,
        int companyId,
        int supplierId,
        CancellationToken cancellationToken)
    {
        var sum = await context.SupplierLedgerEntries
            .Where(entry => entry.CompanyId == companyId && entry.SupplierId == supplierId)
            .SumAsync(entry => (decimal?)entry.Amount, cancellationToken);

        return sum ?? 0m;
    }
}
