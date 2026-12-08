using ClosedXML.Excel;

namespace Tasko.Infrastructure.Reports;

public readonly record struct ReportCell(string? Text, double? Number);

public static class ReportSheet
{
    public static byte[] Build(string sheetName, IReadOnlyList<string> headers, IReadOnlyList<IReadOnlyList<ReportCell>> rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet(sheetName);
        for (var column = 0; column < headers.Count; column++)
        {
            sheet.Cell(1, column + 1).Value = headers[column];
        }

        sheet.Row(1).Style.Font.Bold = true;
        for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            var row = rows[rowIndex];
            for (var column = 0; column < row.Count; column++)
            {
                var cell = row[column];
                sheet.Cell(rowIndex + 2, column + 1).Value = cell.Number is double number ? number : cell.Text ?? string.Empty;
            }
        }

        sheet.Columns().AdjustToContents();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }
}
