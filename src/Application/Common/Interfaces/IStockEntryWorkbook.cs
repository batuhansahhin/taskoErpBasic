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

/// <summary>Devir Girişi ve Manuel Giriş için ortak taslak Excel: 1. satır başlık, 2. satır örnek (okunmaz), veri 3. satırdan başlar.</summary>
public interface IStockEntryWorkbook
{
    byte[] CreateTemplate();

    StockEntryExcelSheet Read(byte[] content);
}
