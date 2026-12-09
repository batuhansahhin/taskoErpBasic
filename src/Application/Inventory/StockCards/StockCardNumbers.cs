using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Inventory;

namespace Tasko.Application.Inventory.StockCards;

internal static class StockCardNumbers
{
    /// <summary>
    /// Kategori sırasını atomik olarak bir artırır ve yeni kodu döner. Eşzamanlı kart açılışında
    /// aynı kodun iki kez verilmemesi için çağıran işlem bir veritabanı transaction'ı içinde olmalıdır.
    /// </summary>
    public static async Task<string> NextAsync(
        IApplicationDbContext context,
        int companyId,
        string categoryCode,
        CancellationToken cancellationToken)
    {
        var key = Key(categoryCode);
        var updated = await context.NumberSequences
            .Where(s => s.CompanyId == companyId && s.DocumentType == key)
            .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.LastNumber, s => s.LastNumber + 1), cancellationToken);
        if (updated == 0)
        {
            context.NumberSequences.Add(new Domain.Entities.NumberSequence
            {
                CompanyId = companyId,
                DocumentType = key,
                LastNumber = 1
            });
            await context.SaveChangesAsync(cancellationToken);
            return StockCardCodes.Format(categoryCode, 1);
        }

        var last = await context.NumberSequences
            .AsNoTracking()
            .Where(s => s.CompanyId == companyId && s.DocumentType == key)
            .Select(s => s.LastNumber)
            .SingleAsync(cancellationToken);
        return StockCardCodes.Format(categoryCode, last);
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

    private static string Key(string categoryCode) => $"StockCard:{categoryCode}";
}
