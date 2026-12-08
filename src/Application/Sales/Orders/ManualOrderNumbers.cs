using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Entities;

namespace Tasko.Application.Sales.Orders;

internal static class ManualOrderNumbers
{
    public static async Task<string> NextAsync(IApplicationDbContext context, int companyId, CancellationToken cancellationToken)
    {
        const string key = "ManualOrder";
        var sequence = await context.NumberSequences
            .SingleOrDefaultAsync(item => item.CompanyId == companyId && item.DocumentType == key, cancellationToken);
        if (sequence is null)
        {
            sequence = new NumberSequence
            {
                CompanyId = companyId,
                DocumentType = key,
                LastNumber = 0
            };
            context.NumberSequences.Add(sequence);
        }

        sequence.LastNumber++;
        return $"MAN-{sequence.LastNumber:000000}";
    }
}
