namespace Tasko.Application.Common.Interfaces;

public record OpeningStockExcelRow(int RowNumber, string Barcode, decimal Quantity, decimal UnitCost);

public interface IOpeningStockWorkbook
{
    byte[] CreateTemplate();

    IReadOnlyList<OpeningStockExcelRow> Read(byte[] content);
}
