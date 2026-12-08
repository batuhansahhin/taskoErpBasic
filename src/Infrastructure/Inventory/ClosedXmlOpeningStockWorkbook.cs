using System.Globalization;
using ClosedXML.Excel;
using Tasko.Application.Common.Interfaces;

namespace Tasko.Infrastructure.Inventory;

public class ClosedXmlOpeningStockWorkbook : IOpeningStockWorkbook
{
    public byte[] CreateTemplate()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Devir");
        sheet.Cell(1, 1).Value = "Barkod";
        sheet.Cell(1, 2).Value = "Adet";
        sheet.Cell(1, 3).Value = "BirimMaliyet";
        sheet.Cell(2, 1).Value = "8690000000001";
        sheet.Cell(2, 2).Value = 10;
        sheet.Cell(2, 3).Value = 12.5m;
        sheet.Cell(3, 1).Value = "8690000000002";
        sheet.Cell(3, 2).Value = 4;
        sheet.Cell(3, 3).Value = 8m;
        sheet.Row(1).Style.Font.Bold = true;
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public IReadOnlyList<OpeningStockExcelRow> Read(byte[] content)
    {
        using var stream = new MemoryStream(content);
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheets.First();
        var columns = sheet.Row(1).CellsUsed().ToDictionary(cell => cell.GetString().Trim(), cell => cell.Address.ColumnNumber, StringComparer.OrdinalIgnoreCase);
        foreach (var header in new[] { "Barkod", "Adet", "BirimMaliyet" })
        {
            if (!columns.ContainsKey(header))
            {
                throw new InvalidOperationException($"Kolon eksik: {header}");
            }
        }

        var rows = new List<OpeningStockExcelRow>();
        foreach (var row in sheet.RowsUsed().Skip(1))
        {
            var barcode = row.Cell(columns["Barkod"]).GetString().Trim();
            if (string.IsNullOrWhiteSpace(barcode))
            {
                continue;
            }

            rows.Add(new OpeningStockExcelRow(row.RowNumber(), barcode, Number(row, columns["Adet"]), Number(row, columns["BirimMaliyet"])));
        }

        return rows;
    }

    private static decimal Number(IXLRow row, int column)
    {
        var cell = row.Cell(column);
        if (cell.TryGetValue(out decimal number))
        {
            return number;
        }

        var text = cell.GetString().Trim();
        return decimal.TryParse(text, NumberStyles.Number, CultureInfo.GetCultureInfo("tr-TR"), out var parsed)
            || decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out parsed)
            ? parsed
            : 0m;
    }
}
