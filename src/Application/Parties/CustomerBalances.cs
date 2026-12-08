using Tasko.Application.Common.Interfaces;

namespace Tasko.Application.Parties;

internal static class CustomerBalances
{
    public static async Task<decimal> OfAsync(
        IApplicationDbContext context,
        int companyId,
        int customerId,
        CancellationToken cancellationToken)
    {
        var sum = await context.CustomerLedgerEntries
            .Where(entry => entry.CompanyId == companyId && entry.CustomerId == customerId)
            .SumAsync(entry => (decimal?)entry.Amount, cancellationToken);

        return sum ?? 0m;
    }
}
