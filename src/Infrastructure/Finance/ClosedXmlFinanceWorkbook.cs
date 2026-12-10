using System.Globalization;
using ClosedXML.Excel;
using Tasko.Application.Common.Interfaces;

namespace Tasko.Infrastructure.Finance;

public class ClosedXmlFinanceWorkbook : IFinanceWorkbook
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public byte[] CreateTemplate(string sheetName, IReadOnlyList<string> headers, IReadOnlyList<IReadOnlyDictionary<string, string>> samples)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet(sheetName);
        for (var i = 0; i < headers.Count; i++)
        {
            sheet.Cell(1, i + 1).Value = headers[i];
            sheet.Column(i + 1).Style.NumberFormat.Format = "@";
        }

        for (var row = 0; row < samples.Count; row++)
        {
            for (var i = 0; i < headers.Count; i++)
            {
                if (samples[row].TryGetValue(headers[i], out var value))
                {
                    sheet.Cell(row + 2, i + 1).SetValue(value);
                }
            }
        }

        sheet.Row(1).Style.Font.Bold = true;
        sheet.Columns().AdjustToContents();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public IReadOnlyList<FinanceExcelRow> Read(byte[] content, IReadOnlyList<string> headers)
    {
        using var stream = new MemoryStream(content);
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheets.First();
        var present = sheet.Row(1).CellsUsed()
            .Select(cell => (Normalized: Normalize(cell.GetString()), Column: cell.Address.ColumnNumber))
            .ToList();

        var map = new Dictionary<string, int>(StringComparer.Ordinal);
        var missing = new List<string>();
        foreach (var header in headers)
        {
            var match = present.FirstOrDefault(item => item.Normalized == Normalize(header));
            if (match.Column == 0)
            {
                missing.Add(header);
                continue;
            }

            map[header] = match.Column;
        }

        if (missing.Count > 0)
        {
            throw new InvalidOperationException($"Kolon eksik: {string.Join(", ", missing)}");
        }

        var rows = new List<FinanceExcelRow>();
        foreach (var row in sheet.RowsUsed().Skip(1))
        {
            var values = map.ToDictionary(pair => pair.Key, pair => CellText(row.Cell(pair.Value)), StringComparer.Ordinal);
            if (values.Values.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            rows.Add(new FinanceExcelRow(row.RowNumber(), values));
        }

        return rows;
    }

    private static string CellText(IXLCell cell)
    {
        if (cell.DataType == XLDataType.DateTime && cell.TryGetValue(out DateTime date))
        {
            return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        if (cell.DataType == XLDataType.Number && cell.TryGetValue(out decimal number))
        {
            return number.ToString("0.############", CultureInfo.InvariantCulture);
        }

        return cell.GetString().Trim();
    }

    private static string Normalize(string header) =>
        string.Concat(header.Where(c => !char.IsWhiteSpace(c))).ToLower(Turkish);
}
