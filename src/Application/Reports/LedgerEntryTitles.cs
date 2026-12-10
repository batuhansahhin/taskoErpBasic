using Tasko.Application.Finance.Import;
using Tasko.Domain.Enums;

namespace Tasko.Application.Reports;

/// <summary>
/// Ekstre satır başlığı: finans fişinden gelen satır fişin tipini (Tahsilat Makbuzu, Virman...), mağaza satışından gelen
/// satır "Mağaza satışı" yazar; diğerleri defter tipinin başlığını kullanır.
/// </summary>
internal static class LedgerEntryTitles
{
    public static string For(StockDocumentType? stockType, FinanceDocumentType? financeType, string fallback)
    {
        if (financeType is FinanceDocumentType type && FinanceImportLabels.Types.TryGetValue(type, out var label))
        {
            return label;
        }

        return stockType == StockDocumentType.StoreSale ? "Mağaza satışı" : fallback;
    }
}
