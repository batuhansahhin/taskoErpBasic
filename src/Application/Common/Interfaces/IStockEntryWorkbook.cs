namespace Tasko.Application.Common.Interfaces;

/// <summary>Excel satırının ham değeri. Sayı hücresi çözülemezse <c>Quantity</c>/<c>UnitCost</c> null, metni <c>*Text</c> alanındadır.</summary>
public record StockEntryExcelRow(
    int RowNumber,
    string Code,
    string QuantityText,
    decimal? Quantity,
    string UnitCostText,
    decimal? UnitCost,
    string Note);

public record StockEntryExcelSheet(IReadOnlyList<string> MissingColumns, IReadOnlyList<StockEntryExcelRow> Rows);

/// <summary>Giriş: Devir Girişi / Manuel Giriş (miktar, maliyet, not). Sayım: yalnız stok kodu ve sayılan miktar.</summary>
public enum StockEntryExcelKind
{
    Entry = 0,
    Count = 1
}

/// <summary>Taslak Excel: 1. satır başlık, 2. satır örnek (okunmaz), veri 3. satırdan başlar.</summary>
public interface IStockEntryWorkbook
{
    byte[] CreateTemplate(StockEntryExcelKind kind = StockEntryExcelKind.Entry);

    StockEntryExcelSheet Read(byte[] content, StockEntryExcelKind kind = StockEntryExcelKind.Entry);
}
