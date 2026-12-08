using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Numbering;
using Tasko.Domain.Entities;

namespace Tasko.Application.Numbering;

internal static class NumberSeriesBook
{
    public static async Task EnsureAsync(IApplicationDbContext context, int companyId, CancellationToken cancellationToken)
    {
        var existing = await context.NumberSeries
            .Where(item => item.CompanyId == companyId)
            .Select(item => item.Key)
            .ToListAsync(cancellationToken);
        foreach (var item in NumberSeriesCatalog.Defaults)
        {
            if (existing.Contains(item.Key))
            {
                continue;
            }

            context.NumberSeries.Add(new NumberSeries
            {
                CompanyId = companyId,
                Key = item.Key,
                Title = item.Title,
                Prefix = item.Prefix,
                Digits = item.Digits
            });
        }

        if (context.NumberSeries.Local.Any(item => item.CompanyId == companyId && item.Id == 0))
        {
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    public static async Task<string> NextAsync(IApplicationDbContext context, int companyId, string key, CancellationToken cancellationToken)
    {
        await EnsureAsync(context, companyId, cancellationToken);
        var series = await context.NumberSeries
            .SingleAsync(item => item.CompanyId == companyId && item.Key == key, cancellationToken);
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
        return NumberSeriesCatalog.Format(series.Prefix, series.Digits, sequence.LastNumber);
    }

    public static async Task<string> PeekAsync(IApplicationDbContext context, int companyId, string key, CancellationToken cancellationToken)
    {
        await EnsureAsync(context, companyId, cancellationToken);
        var series = await context.NumberSeries
            .AsNoTracking()
            .SingleAsync(item => item.CompanyId == companyId && item.Key == key, cancellationToken);
        var last = await context.NumberSequences
            .AsNoTracking()
            .Where(item => item.CompanyId == companyId && item.DocumentType == key)
            .Select(item => item.LastNumber)
            .SingleOrDefaultAsync(cancellationToken);
        return NumberSeriesCatalog.Format(series.Prefix, series.Digits, last + 1);
    }
}
