using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Enums;

namespace Tasko.Application.Finance.CashCloses;

internal static class CashCloseMath
{
    public static async Task<CashFigures> ReadAsync(IApplicationDbContext context, int companyId, DateOnly date, CancellationToken cancellationToken)
    {
        var collections = await context.CustomerLedgerEntries
            .AsNoTracking()
            .Where(entry => entry.CompanyId == companyId
                && entry.EntryType == CustomerLedgerEntryType.Collection
                && entry.TransactionDate == date
                && (entry.PaymentMethod == PaymentMethod.Cash || entry.PaymentMethod == PaymentMethod.Card))
            .Select(entry => new { entry.PaymentMethod, entry.Amount })
            .ToListAsync(cancellationToken);

        var collectionCash = collections.Where(item => item.PaymentMethod == PaymentMethod.Cash).Sum(item => -item.Amount);
        var card = collections.Where(item => item.PaymentMethod == PaymentMethod.Card).Sum(item => -item.Amount);
        return new CashFigures(collectionCash, collectionCash, card);
    }
}

/// <summary>Kasa kapanışı: beklenen nakit = nakit tahsilat (POS kapsam dışı).</summary>
internal readonly record struct CashFigures(decimal CollectionCash, decimal ExpectedCash, decimal CardTotal);
