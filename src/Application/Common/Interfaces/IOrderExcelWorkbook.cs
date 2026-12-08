namespace Tasko.Application.Common.Interfaces;

public record OrderTemplateStockRow(string? Barcode, string Name, decimal NetQuantity);

public record OrderExcelRow(
    int RowNumber,
    string OrderNumber,
    string Channel,
    string CustomerName,
    string? Phone,
    string? City,
    string? District,
    string? Address,
    string? CargoCode,
    string Barcode,
    decimal Quantity,
    decimal? UnitPrice);

public record OrderExportLine(
    string OrderNumber,
    string Channel,
    DateOnly OrderDate,
    string CustomerName,
    string? City,
    string? District,
    string? CargoCode,
    string Barcode,
    decimal Quantity,
    decimal UnitPrice,
    string DocumentNo,
    string Status);

public interface IOrderExcelWorkbook
{
    byte[] CreateTemplate(IReadOnlyList<OrderTemplateStockRow> stock);

    IReadOnlyList<OrderExcelRow> Read(byte[] content);

    byte[] Export(IReadOnlyList<OrderExportLine> rows);
}
