using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Inventory;

namespace Tasko.Application.Inventory.StockCards;

internal static class StockCardNumbers
{
    public static async Task<string> NextAsync(
        IApplicationDbContext context,
        int companyId,
        string categoryCode,
        CancellationToken cancellationToken)
    {
        var sequence = await SequenceAsync(context, companyId, categoryCode, cancellationToken);
        sequence.LastNumber++;

        return StockCardCodes.Format(categoryCode, sequence.LastNumber);
    }

    public static async Task<string> PeekAsync(
        IApplicationDbContext context,
        int companyId,
        string categoryCode,
        CancellationToken cancellationToken)
    {
        var sequence = await context.NumberSequences
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.CompanyId == companyId && s.DocumentType == Key(categoryCode), cancellationToken);

        return StockCardCodes.Format(categoryCode, (sequence?.LastNumber ?? 0) + 1);
    }

    private static async Task<Domain.Entities.NumberSequence> SequenceAsync(
        IApplicationDbContext context,
        int companyId,
        string categoryCode,
        CancellationToken cancellationToken)
    {
        var key = Key(categoryCode);
        var sequence = await context.NumberSequences
            .SingleOrDefaultAsync(s => s.CompanyId == companyId && s.DocumentType == key, cancellationToken);

        if (sequence is not null)
        {
            return sequence;
        }

        sequence = new Domain.Entities.NumberSequence
        {
            CompanyId = companyId,
            DocumentType = key,
            LastNumber = 0
        };
        context.NumberSequences.Add(sequence);

        return sequence;
    }

    private static string Key(string categoryCode) => $"StockCard:{categoryCode}";
}
