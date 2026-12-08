namespace Tasko.Application.Common.Interfaces;

public record B2CCatalogExcelRow(
    int RowNumber,
    string Code,
    string? CategoryCode,
    bool? IsPublished,
    decimal? SalePrice,
    bool? IsFeatured,
    int? DisplayOrder);

public record B2CCatalogExportLine(
    string Code,
    string Name,
    string CategoryCode,
    string CategoryName,
    bool IsPublished,
    decimal SalePrice,
    bool IsFeatured,
    int DisplayOrder);

public interface IB2CCatalogWorkbook
{
    byte[] Export(IReadOnlyList<B2CCatalogExportLine> rows);

    IReadOnlyList<B2CCatalogExcelRow> Read(byte[] content);
}
