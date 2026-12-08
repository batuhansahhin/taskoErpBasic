using Tasko.Application.Common.Interfaces;
using Tasko.Application.Numbering;

namespace Tasko.Application.Parties;

internal static class PartyNumbers
{
    public static Task<string> NextAsync(
        IApplicationDbContext context,
        int companyId,
        string key,
        CancellationToken cancellationToken)
    {
        return NumberSeriesBook.NextAsync(context, companyId, key, cancellationToken);
    }

    public static Task<string> PeekAsync(
        IApplicationDbContext context,
        int companyId,
        string key,
        CancellationToken cancellationToken)
    {
        return NumberSeriesBook.PeekAsync(context, companyId, key, cancellationToken);
    }
}
