using System.Globalization;
using Tasko.Application.Common.Interfaces;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Finance.Import;

public class FinanceImportRowDto
{
    public int RowNumber { get; init; }

    /// <summary>Satırı tanıtan metin: masraf kartında kod/ad, fiş satırında fiş grubu ve tipi; aktarım sonrası oluşan kod veya belge no.</summary>
    public string Label { get; set; } = string.Empty;

    public bool IsValid => Errors.Count == 0;

    public List<string> Errors { get; init; } = [];
}

public class FinanceImportDto
{
    public bool Imported { get; init; }

    public int ValidCount { get; init; }

    public int ErrorCount { get; init; }

    /// <summary>Aktarımda oluşan kart kodları veya taslak fiş numaraları.</summary>
    public IReadOnlyList<string> Created { get; init; } = [];

    public IReadOnlyList<FinanceImportRowDto> Rows { get; init; } = [];
}

internal static class FinanceImportParsing
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    private static readonly string[] DateFormats = ["yyyy-MM-dd", "dd.MM.yyyy", "d.M.yyyy", "dd/MM/yyyy", "d/M/yyyy"];

    public static IReadOnlyList<FinanceExcelRow> ReadRows(IFinanceWorkbook workbook, byte[] content, IReadOnlyList<string> headers)
    {
        IReadOnlyList<FinanceExcelRow> rows;
        try
        {
            rows = workbook.Read(content, headers);
        }
        catch (InvalidOperationException ex) when (ex.Message.StartsWith("Kolon eksik", StringComparison.Ordinal))
        {
            throw new ValidationException([new ValidationFailure("file", ex.Message)]);
        }
        catch (Exception)
        {
            throw new ValidationException([new ValidationFailure("file", "Excel dosyası okunamadı.")]);
        }

        if (rows.Count == 0)
        {
            throw new ValidationException([new ValidationFailure("file", "Excel dosyasında satır yok.")]);
        }

        return rows;
    }

    /// <summary>Hücre metninden tutar okur: Excel sayısı (nokta) veya Türkçe yazım (1.250,50).</summary>
    public static bool TryDecimal(string text, out decimal value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var trimmed = text.Trim().Replace("%", string.Empty).Replace("TL", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
        return trimmed.Contains(',')
            ? decimal.TryParse(trimmed, NumberStyles.Number, Turkish, out value)
            : decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
    }

    public static bool TryDate(string text, out DateOnly value) =>
        DateOnly.TryParseExact(text.Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out value);

    /// <summary>Karşılaştırma anahtarı: boşluksuz, Türkçe küçük harf.</summary>
    public static string Key(string text) => string.Concat(text.Where(c => !char.IsWhiteSpace(c))).ToLower(Turkish);
}
