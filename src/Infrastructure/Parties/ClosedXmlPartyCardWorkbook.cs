using System.Globalization;
using ClosedXML.Excel;
using Tasko.Application.Common.Interfaces;

namespace Tasko.Infrastructure.Parties;

public class ClosedXmlPartyCardWorkbook : IPartyCardWorkbook
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public byte[] CreateTemplate(bool suppliers)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet(suppliers ? "Tedarikçi Kartı" : "Müşteri Kartı");
        var columns = PartyCardExcelColumns.Ordered;
        for (var i = 0; i < columns.Count; i++)
        {
            sheet.Cell(1, i + 1).Value = columns[i].Header;
            sheet.Column(i + 1).Style.NumberFormat.Format = "@";
        }

        var category = suppliers ? "320.01" : "120.01";
        WriteSample(sheet, 2, new Dictionary<string, string>
        {
            [PartyCardExcelColumns.Category] = category,
            [PartyCardExcelColumns.Name] = "Örnek Ticaret Ltd. Şti.",
            [PartyCardExcelColumns.Title] = "Örnek Ticaret Ltd. Şti.",
            [PartyCardExcelColumns.Currency] = "TRY",
            [PartyCardExcelColumns.Kind] = "Şirket",
            [PartyCardExcelColumns.TaxOffice] = "KADIKÖY VERGİ DAİRESİ",
            [PartyCardExcelColumns.Vkn] = "1234567890",
            [PartyCardExcelColumns.OnlineReconciliation] = "Hayır",
            [PartyCardExcelColumns.UsedOnInvoice] = "Evet",
            [PartyCardExcelColumns.AddressType] = "Fatura Adresi",
            [PartyCardExcelColumns.Country] = "Türkiye",
            [PartyCardExcelColumns.City] = "İstanbul",
            [PartyCardExcelColumns.District] = "Kadıköy",
            [PartyCardExcelColumns.Street] = "Moda Cad.",
            [PartyCardExcelColumns.BuildingNo] = "12",
            [PartyCardExcelColumns.PostalCode] = "34710",
            [PartyCardExcelColumns.ContactType] = "E-posta",
            [PartyCardExcelColumns.ContactValue] = "muhasebe@ornek.test",
            [PartyCardExcelColumns.PaymentTermDays] = "30",
            [PartyCardExcelColumns.ContactPerson] = "Mehmet Kaya",
            [PartyCardExcelColumns.EInvoice] = "Evet",
            [PartyCardExcelColumns.EDespatch] = "Hayır"
        });
        WriteSample(sheet, 3, new Dictionary<string, string>
        {
            [PartyCardExcelColumns.Category] = category,
            [PartyCardExcelColumns.Name] = "Ayşe Yılmaz",
            [PartyCardExcelColumns.FirstName] = "Ayşe",
            [PartyCardExcelColumns.LastName] = "Yılmaz",
            [PartyCardExcelColumns.Currency] = "TRY",
            [PartyCardExcelColumns.Kind] = "Kişi",
            [PartyCardExcelColumns.Tckn] = "10000000146",
            [PartyCardExcelColumns.OnlineReconciliation] = "Hayır",
            [PartyCardExcelColumns.UsedOnInvoice] = "Evet",
            [PartyCardExcelColumns.ContactType] = "Cep Telefonu",
            [PartyCardExcelColumns.ContactValue] = "5551112233",
            [PartyCardExcelColumns.EInvoice] = "Hayır",
            [PartyCardExcelColumns.EDespatch] = "Hayır"
        });

        sheet.Row(1).Style.Font.Bold = true;
        sheet.Columns().AdjustToContents();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public IReadOnlyList<PartyCardExcelRow> Read(byte[] content)
    {
        using var stream = new MemoryStream(content);
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheets.First();
        var headers = sheet.Row(1).CellsUsed()
            .Select(cell => (Normalized: Normalize(cell.GetString()), Column: cell.Address.ColumnNumber))
            .ToList();

        var map = new Dictionary<string, int>(StringComparer.Ordinal);
        var missing = new List<string>();
        foreach (var (header, key) in PartyCardExcelColumns.Ordered)
        {
            var normalized = Normalize(header);
            var match = headers.FirstOrDefault(item => item.Normalized == normalized && !map.ContainsValue(item.Column));
            if (match.Column == 0)
            {
                missing.Add(header);
                continue;
            }

            map[key] = match.Column;
        }

        if (missing.Count > 0)
        {
            throw new InvalidOperationException($"Kolon eksik: {string.Join(", ", missing.Distinct())}");
        }

        var rows = new List<PartyCardExcelRow>();
        foreach (var row in sheet.RowsUsed().Skip(1))
        {
            var values = map.ToDictionary(pair => pair.Key, pair => CellText(row.Cell(pair.Value)), StringComparer.Ordinal);
            if (values.Values.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            rows.Add(new PartyCardExcelRow(row.RowNumber(), values));
        }

        return rows;
    }

    private static void WriteSample(IXLWorksheet sheet, int row, IReadOnlyDictionary<string, string> values)
    {
        var columns = PartyCardExcelColumns.Ordered;
        for (var i = 0; i < columns.Count; i++)
        {
            if (values.TryGetValue(columns[i].Key, out var value))
            {
                sheet.Cell(row, i + 1).SetValue(value);
            }
        }
    }

    private static string CellText(IXLCell cell)
    {
        if (cell.DataType == XLDataType.Number && cell.TryGetValue(out decimal number))
        {
            return number.ToString("0.############", CultureInfo.InvariantCulture);
        }

        return cell.GetString().Trim();
    }

    private static string Normalize(string header) =>
        string.Concat(header.Where(c => !char.IsWhiteSpace(c))).ToLower(Turkish);
}
