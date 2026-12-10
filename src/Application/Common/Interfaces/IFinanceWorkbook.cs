namespace Tasko.Application.Common.Interfaces;

/// <summary>Finans aktarım dosyasının bir satırı; değerler kolon başlığıyla ham metin olarak tutulur.</summary>
public record FinanceExcelRow(int RowNumber, IReadOnlyDictionary<string, string> Values)
{
    public string Get(string header) => Values.TryGetValue(header, out var value) ? value.Trim() : string.Empty;
}

/// <summary>Masraf Kartı Aktarım Şablonu kolonları.</summary>
public static class ExpenseCardExcelColumns
{
    public const string Code = "Kod";
    public const string Name = "Ad";
    public const string VatRate = "Alış KDV %";
    public const string Description = "Açıklama";
    public const string Active = "Aktif";

    public static readonly IReadOnlyList<string> Ordered = [Code, Name, VatRate, Description, Active];
}

/// <summary>
/// Finans Fişi Aktarım Şablonu kolonları. Her satır bir fiş satırıdır; aynı "Fiş Grubu" değerini taşıyan satırlar tek fiş olur.
/// Başlıklı fişlerde (tahsilat, tediye, havale, masraf) "Tutar", virman ve cari devirde "Borç" / "Alacak" kullanılır.
/// </summary>
public static class FinanceDocumentExcelColumns
{
    public const string Group = "Fiş Grubu";
    public const string Type = "Fiş Tipi";
    public const string Date = "Tarih";
    public const string Description = "Açıklama";
    public const string HeaderKind = "Başlık Kart Türü";
    public const string HeaderCode = "Başlık Kart Kodu";
    public const string LineKind = "Satır Kart Türü";
    public const string LineCode = "Satır Kart Kodu";
    public const string Amount = "Tutar";
    public const string Debit = "Borç";
    public const string Credit = "Alacak";
    public const string VatRate = "KDV %";
    public const string Note = "Satır Notu";

    public static readonly IReadOnlyList<string> Ordered =
        [Group, Type, Date, Description, HeaderKind, HeaderCode, LineKind, LineCode, Amount, Debit, Credit, VatRate, Note];
}

public interface IFinanceWorkbook
{
    /// <summary>Başlık satırı ve örnek satırlarla şablon üretir.</summary>
    byte[] CreateTemplate(string sheetName, IReadOnlyList<string> headers, IReadOnlyList<IReadOnlyDictionary<string, string>> samples);

    /// <summary>İlk sayfayı başlıklara göre okur; eksik kolon varsa "Kolon eksik: ..." mesajlı <see cref="InvalidOperationException"/> atar.</summary>
    IReadOnlyList<FinanceExcelRow> Read(byte[] content, IReadOnlyList<string> headers);
}
