using System.Globalization;
using ClosedXML.Excel;
using Tasko.Application.Common.Interfaces;

namespace Tasko.Infrastructure.Inventory;

public class ClosedXmlStockEntryWorkbook : IStockEntryWorkbook
{
    public const string CodeHeader = "Stok Kodu / Barkod *";
    public const string QuantityHeader = "Miktar *";
    public const string UnitCostHeader = "Birim Maliyet (TL)";
    public const string NoteHeader = "Satır Notu";
    public const string CountedHeader = "Sayılan Miktar *";

    private const int ExampleRow = 2;
    private static readonly XLColor Required = XLColor.FromHtml("#DC2626");
    private static readonly XLColor Optional = XLColor.FromHtml("#111827");

    public byte[] CreateTemplate(StockEntryExcelKind kind = StockEntryExcelKind.Entry)
    {
        if (kind == StockEntryExcelKind.Count)
        {
            return CreateCountTemplate();
        }

        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Stok Girişi");
        string[] headers = [CodeHeader, QuantityHeader, UnitCostHeader, NoteHeader];
        for (var column = 1; column <= headers.Length; column++)
        {
            var cell = sheet.Cell(1, column);
            cell.Value = headers[column - 1];
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = headers[column - 1].EndsWith('*') ? Required : Optional;
        }

        sheet.Cell(1, 3).CreateComment().AddText(
            "Boş bırakılabilir. Manuel Giriş'te kartın alış fiyatı, o da yoksa son alış maliyeti otomatik gelir; Devir Girişi'nde 0 kalır.");

        sheet.Cell(ExampleRow, 1).Value = "STK-0001";
        sheet.Cell(ExampleRow, 2).Value = 10;
        sheet.Cell(ExampleRow, 3).Value = 12.5m;
        sheet.Cell(ExampleRow, 4).Value = "Örnek satır: okunmaz, kendi satırlarınızı 3. satırdan itibaren girin";
        sheet.Row(ExampleRow).Style.Font.Italic = true;
        sheet.Row(ExampleRow).Style.Font.FontColor = XLColor.FromHtml("#6B7280");

        sheet.Column(1).Width = 24;
        sheet.Column(2).Width = 12;
        sheet.Column(3).Width = 20;
        sheet.Column(4).Width = 40;
        sheet.SheetView.FreezeRows(1);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public StockEntryExcelSheet Read(byte[] content, StockEntryExcelKind kind = StockEntryExcelKind.Entry)
    {
        var count = kind == StockEntryExcelKind.Count;
        var quantityHeader = count ? CountedHeader : QuantityHeader;
        using var stream = new MemoryStream(content);
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheets.First();
        var columns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var cell in sheet.Row(1).CellsUsed())
        {
            columns.TryAdd(Normalize(cell.GetString()), cell.Address.ColumnNumber);
        }

        var missing = new[] { CodeHeader, quantityHeader }
            .Where(header => !columns.ContainsKey(Normalize(header)))
            .ToList();
        if (missing.Count > 0)
        {
            return new StockEntryExcelSheet(missing, []);
        }

        var codeColumn = columns[Normalize(CodeHeader)];
        var quantityColumn = columns[Normalize(quantityHeader)];
        var costColumn = count ? 0 : columns.GetValueOrDefault(Normalize(UnitCostHeader));
        var noteColumn = count ? 0 : columns.GetValueOrDefault(Normalize(NoteHeader));
        var rows = new List<StockEntryExcelRow>();
        var last = sheet.LastRowUsed()?.RowNumber() ?? 0;
        for (var number = ExampleRow + 1; number <= last; number++)
        {
            var row = sheet.Row(number);
            var code = row.Cell(codeColumn).GetString().Trim();
            var quantityText = row.Cell(quantityColumn).GetString().Trim();
            var costText = costColumn > 0 ? row.Cell(costColumn).GetString().Trim() : string.Empty;
            var note = noteColumn > 0 ? row.Cell(noteColumn).GetString().Trim() : string.Empty;
            if (code.Length == 0 && quantityText.Length == 0 && costText.Length == 0 && note.Length == 0)
            {
                continue;
            }

            rows.Add(new StockEntryExcelRow(
                number,
                code,
                quantityText,
                Number(row.Cell(quantityColumn), quantityText),
                costText,
                costColumn > 0 ? Number(row.Cell(costColumn), costText) : null,
                note));
        }

        return new StockEntryExcelSheet([], rows);
    }

    private static byte[] CreateCountTemplate()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Sayım");
        string[] headers = [CodeHeader, CountedHeader];
        for (var column = 1; column <= headers.Length; column++)
        {
            var cell = sheet.Cell(1, column);
            cell.Value = headers[column - 1];
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = Required;
        }

        sheet.Cell(1, 2).CreateComment().AddText(
            "Rafta sayılan fiili miktar. Ürün hiç yoksa 0 yazın. Kayıtlı miktarla fark sayım farkı fişi olur.");

        sheet.Cell(ExampleRow, 1).Value = "STK-0001";
        sheet.Cell(ExampleRow, 2).Value = 8;
        sheet.Cell(ExampleRow, 3).Value = "Örnek satır: okunmaz, kendi satırlarınızı 3. satırdan itibaren girin";
        sheet.Row(ExampleRow).Style.Font.Italic = true;
        sheet.Row(ExampleRow).Style.Font.FontColor = XLColor.FromHtml("#6B7280");

        sheet.Column(1).Width = 24;
        sheet.Column(2).Width = 18;
        sheet.Column(3).Width = 60;
        sheet.SheetView.FreezeRows(1);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static string Normalize(string header) => header.Replace("*", string.Empty).Trim().ToLowerInvariant();

    private static decimal? Number(IXLCell cell, string text)
    {
        if (text.Length == 0)
        {
            return null;
        }

        if (cell.DataType == XLDataType.Number && cell.TryGetValue(out decimal number))
        {
            return number;
        }

        return decimal.TryParse(text, NumberStyles.Number, CultureInfo.GetCultureInfo("tr-TR"), out var parsed)
            || decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out parsed)
            ? parsed
            : null;
    }
}
