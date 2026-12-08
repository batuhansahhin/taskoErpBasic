using Tasko.Application.Common.Interfaces;

namespace Tasko.Application.Parties.Customers;

internal static class CustomerCardLock
{
    public static async Task<bool> HasMovementAsync(IApplicationDbContext context, int companyId, int customerId, CancellationToken cancellationToken)
    {
        if (await context.CustomerLedgerEntries.AnyAsync(entry => entry.CompanyId == companyId && entry.CustomerId == customerId, cancellationToken))
        {
            return true;
        }

        return await context.StockDocuments.AnyAsync(document => document.CompanyId == companyId && document.CustomerId == customerId, cancellationToken);
    }
}
