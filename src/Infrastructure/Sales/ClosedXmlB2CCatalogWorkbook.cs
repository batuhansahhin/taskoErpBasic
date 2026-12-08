using System.Globalization;
using ClosedXML.Excel;
using Tasko.Application.Common.Interfaces;

namespace Tasko.Infrastructure.Sales;

public class ClosedXmlB2CCatalogWorkbook : IB2CCatalogWorkbook
{
    private static readonly string[] Headers =
    [
        "Kod", "Ad", "KategoriKodu", "KategoriAdi", "Yayinda", "B2CFiyat", "OneCikar", "SiraNo"
    ];

    public byte[] Export(IReadOnlyList<B2CCatalogExportLine> rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("B2C_Katalog");
        for (var index = 0; index < Headers.Length; index++)
        {
            sheet.Cell(1, index + 1).Value = Headers[index];
        }

        var rowIndex = 2;
        foreach (var row in rows)
        {
            sheet.Cell(rowIndex, 1).Value = row.Code;
            sheet.Cell(rowIndex, 2).Value = row.Name;
            sheet.Cell(rowIndex, 3).Value = row.CategoryCode;
            sheet.Cell(rowIndex, 4).Value = row.CategoryName;
            sheet.Cell(rowIndex, 5).Value = row.IsPublished ? "Evet" : "Hayir";
            sheet.Cell(rowIndex, 6).Value = row.SalePrice;
            sheet.Cell(rowIndex, 7).Value = row.IsFeatured ? "Evet" : "Hayir";
            sheet.Cell(rowIndex, 8).Value = row.DisplayOrder;
            rowIndex++;
        }

        sheet.Row(1).Style.Font.Bold = true;
        sheet.Columns().AdjustToContents();

        var guide = workbook.AddWorksheet("Kullanim");
        guide.Cell(1, 1).Value = "Kod zorunludur (ürün kart kodu).";
        guide.Cell(2, 1).Value = "Yayinda / OneCikar: Evet veya Hayir.";
        guide.Cell(3, 1).Value = "KategoriKodu mevcut stok kategori kodu olmalıdır.";
        guide.Cell(4, 1).Value = "B2CFiyat sayısal; SiraNo tam sayı.";
        guide.Cell(5, 1).Value = "Ad ve KategoriAdi yalnızca bilgilendirme içindir; içe aktarmada yok sayılır.";
        guide.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public IReadOnlyList<B2CCatalogExcelRow> Read(byte[] content)
    {
        using var stream = new MemoryStream(content);
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheets.First();
        var columns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var cell in sheet.Row(1).CellsUsed())
        {
            columns[cell.GetString().Trim()] = cell.Address.ColumnNumber;
        }

        if (!columns.ContainsKey("Kod"))
        {
            throw new InvalidOperationException("Kolon eksik: Kod");
        }

        var rows = new List<B2CCatalogExcelRow>();
        foreach (var row in sheet.RowsUsed().Skip(1))
        {
            var code = Text(row, columns["Kod"]);
            if (string.IsNullOrWhiteSpace(code))
            {
                continue;
            }

            rows.Add(new B2CCatalogExcelRow(
                row.RowNumber(),
                code.Trim(),
                OptionalText(row, columns, "KategoriKodu"),
                OptionalBool(row, columns, "Yayinda"),
                OptionalDecimal(row, columns, "B2CFiyat"),
                OptionalBool(row, columns, "OneCikar"),
                OptionalInt(row, columns, "SiraNo")));
        }

        return rows;
    }

    private static string Text(IXLRow row, int column) => row.Cell(column).GetFormattedString().Trim();

    private static string? OptionalText(IXLRow row, Dictionary<string, int> columns, string header)
    {
        if (!columns.TryGetValue(header, out var column))
        {
            return null;
        }

        var value = Text(row, column);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static bool? OptionalBool(IXLRow row, Dictionary<string, int> columns, string header)
    {
        var text = OptionalText(row, columns, header);
        if (text is null)
        {
            return null;
        }

        if (text.Equals("Evet", StringComparison.OrdinalIgnoreCase)
            || text.Equals("Yes", StringComparison.OrdinalIgnoreCase)
            || text.Equals("1", StringComparison.OrdinalIgnoreCase)
            || text.Equals("True", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (text.Equals("Hayir", StringComparison.OrdinalIgnoreCase)
            || text.Equals("Hayır", StringComparison.OrdinalIgnoreCase)
            || text.Equals("No", StringComparison.OrdinalIgnoreCase)
            || text.Equals("0", StringComparison.OrdinalIgnoreCase)
            || text.Equals("False", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        throw new InvalidOperationException($"Satır {row.RowNumber()}: {header} için Evet/Hayir beklenir.");
    }

    private static decimal? OptionalDecimal(IXLRow row, Dictionary<string, int> columns, string header)
    {
        if (!columns.TryGetValue(header, out var column))
        {
            return null;
        }

        var cell = row.Cell(column);
        if (cell.IsEmpty())
        {
            return null;
        }

        if (cell.TryGetValue(out double number))
        {
            return Convert.ToDecimal(number, CultureInfo.InvariantCulture);
        }

        var text = cell.GetFormattedString().Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (decimal.TryParse(text.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }

        throw new InvalidOperationException($"Satır {row.RowNumber()}: {header} sayısal olmalı.");
    }

    private static int? OptionalInt(IXLRow row, Dictionary<string, int> columns, string header)
    {
        var value = OptionalDecimal(row, columns, header);
        if (value is null)
        {
            return null;
        }

        return (int)Math.Round(value.Value, MidpointRounding.AwayFromZero);
    }
}
