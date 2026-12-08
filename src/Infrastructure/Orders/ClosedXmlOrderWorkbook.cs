using System.Globalization;
using ClosedXML.Excel;
using Tasko.Application.Common.Interfaces;

namespace Tasko.Infrastructure.Orders;

public class ClosedXmlOrderWorkbook : IOrderExcelWorkbook
{
    private static readonly string[] Headers =
    [
        "SiparisNo", "Kanal", "MusteriAdi", "Telefon", "Il", "Ilce", "Adres", "KargoKodu", "Barkod", "Adet", "BirimFiyat"
    ];

    public byte[] CreateTemplate(IReadOnlyList<OrderTemplateStockRow> stock)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Siparisler");
        for (var index = 0; index < Headers.Length; index++)
        {
            sheet.Cell(1, index + 1).Value = Headers[index];
        }

        var first = stock.FirstOrDefault();
        var second = stock.Skip(1).FirstOrDefault() ?? first;
        WriteSample(sheet, 2, "MAN-ORNEK", first?.Barcode ?? "8690000000001", 1);
        WriteSample(sheet, 3, "MAN-ORNEK-2", second?.Barcode ?? "8690000000002", 2);
        sheet.Row(1).Style.Font.Bold = true;
        sheet.Columns().AdjustToContents();

        var guide = workbook.AddWorksheet("Kullanim_Rehberi");
        guide.Cell(1, 1).Value = "Beklenen değerler";
        guide.Cell(2, 1).Value = "Kanal: Trendyol, Hepsiburada veya Ciceksepeti.";
        guide.Cell(3, 1).Value = "SiparisNo boşsa içe aktarma MAN-000001 serisinden numara verir. Aynı SiparisNo satırları tek siparişte birleşir.";
        guide.Cell(4, 1).Value = "MusteriAdi zorunludur. Adet sıfırdan büyük olmalıdır.";
        guide.Cell(5, 1).Value = "Barkod; ürün barkodu, ek barkod veya pazaryeri eşleştirme barkodu olabilir.";
        guide.Cell(6, 1).Value = "BirimFiyat boşsa kanal satış fiyatı kullanılır.";
        guide.Cell(7, 1).Value = "Kalan net stok, eldeki satılabilir stoktan açık taslak siparişler düşülerek hesaplanır. Bu miktarı aşan satır reddedilir.";
        guide.Cell(9, 1).Value = "Barkod";
        guide.Cell(9, 2).Value = "Urun";
        guide.Cell(9, 3).Value = "KalanNetStok";
        var row = 10;
        foreach (var item in stock)
        {
            guide.Cell(row, 1).Value = item.Barcode ?? string.Empty;
            guide.Cell(row, 2).Value = item.Name;
            guide.Cell(row, 3).Value = item.NetQuantity;
            row++;
        }

        guide.Columns().AdjustToContents();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public IReadOnlyList<OrderExcelRow> Read(byte[] content)
    {
        using var stream = new MemoryStream(content);
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheets.First();
        var columns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var cell in sheet.Row(1).CellsUsed())
        {
            columns[cell.GetString().Trim()] = cell.Address.ColumnNumber;
        }

        foreach (var header in Headers)
        {
            if (!columns.ContainsKey(header))
            {
                throw new InvalidOperationException($"Kolon eksik: {header}");
            }
        }

        var rows = new List<OrderExcelRow>();
        foreach (var row in sheet.RowsUsed().Skip(1))
        {
            var barcode = Text(row, columns["Barkod"]);
            var customer = Text(row, columns["MusteriAdi"]);
            var orderNumber = Text(row, columns["SiparisNo"]);
            if (string.IsNullOrWhiteSpace(barcode) && string.IsNullOrWhiteSpace(customer) && string.IsNullOrWhiteSpace(orderNumber))
            {
                continue;
            }

            rows.Add(new OrderExcelRow(
                row.RowNumber(),
                orderNumber,
                Text(row, columns["Kanal"]),
                customer,
                Blank(Text(row, columns["Telefon"])),
                Blank(Text(row, columns["Il"])),
                Blank(Text(row, columns["Ilce"])),
                Blank(Text(row, columns["Adres"])),
                Blank(Text(row, columns["KargoKodu"])),
                barcode,
                Decimal(row, columns["Adet"]),
                NullableDecimal(row, columns["BirimFiyat"])));
        }

        return rows;
    }

    public byte[] Export(IReadOnlyList<OrderExportLine> rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Siparisler");
        var headers = Headers.Concat(["BelgeNo", "Durum"]).ToArray();
        for (var index = 0; index < headers.Length; index++)
        {
            sheet.Cell(1, index + 1).Value = headers[index];
        }

        var rowNumber = 2;
        foreach (var row in rows)
        {
            sheet.Cell(rowNumber, 1).Value = row.OrderNumber;
            sheet.Cell(rowNumber, 2).Value = row.Channel;
            sheet.Cell(rowNumber, 3).Value = row.CustomerName;
            sheet.Cell(rowNumber, 5).Value = row.City ?? string.Empty;
            sheet.Cell(rowNumber, 6).Value = row.District ?? string.Empty;
            sheet.Cell(rowNumber, 8).Value = row.CargoCode ?? string.Empty;
            sheet.Cell(rowNumber, 9).Value = row.Barcode;
            sheet.Cell(rowNumber, 10).Value = row.Quantity;
            sheet.Cell(rowNumber, 11).Value = row.UnitPrice;
            sheet.Cell(rowNumber, 12).Value = row.DocumentNo;
            sheet.Cell(rowNumber, 13).Value = row.Status;
            rowNumber++;
        }

        sheet.Row(1).Style.Font.Bold = true;
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void WriteSample(IXLWorksheet sheet, int row, string orderNumber, string barcode, decimal quantity)
    {
        sheet.Cell(row, 1).Value = orderNumber;
        sheet.Cell(row, 2).Value = "Trendyol";
        sheet.Cell(row, 3).Value = "Ayşe Yılmaz";
        sheet.Cell(row, 4).Value = "5551112233";
        sheet.Cell(row, 5).Value = "Kocaeli";
        sheet.Cell(row, 6).Value = "İzmit";
        sheet.Cell(row, 7).Value = "Demo sokak 1";
        sheet.Cell(row, 8).Value = "KRG1001";
        sheet.Cell(row, 9).Value = barcode;
        sheet.Cell(row, 10).Value = quantity;
        sheet.Cell(row, 11).Value = 120m;
    }

    private static string Text(IXLRow row, int column) => row.Cell(column).GetString().Trim();

    private static string? Blank(string value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static decimal Decimal(IXLRow row, int column)
    {
        var cell = row.Cell(column);
        if (cell.TryGetValue(out decimal number))
        {
            return number;
        }

        return decimal.TryParse(cell.GetString().Trim(), NumberStyles.Number, CultureInfo.GetCultureInfo("tr-TR"), out var parsed)
            || decimal.TryParse(cell.GetString().Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out parsed)
            ? parsed
            : 0m;
    }

    private static decimal? NullableDecimal(IXLRow row, int column)
    {
        var text = row.Cell(column).GetString().Trim();
        if (string.IsNullOrWhiteSpace(text) && !row.Cell(column).TryGetValue(out decimal _))
        {
            return null;
        }

        var value = Decimal(row, column);
        return value > 0 ? value : null;
    }
}
