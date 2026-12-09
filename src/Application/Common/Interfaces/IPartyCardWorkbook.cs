namespace Tasko.Application.Common.Interfaces;

/// <summary>Cari kart aktarım dosyasının bir satırı; değerler <see cref="PartyCardExcelColumns"/> anahtarlarıyla ham metin olarak tutulur.</summary>
public record PartyCardExcelRow(int RowNumber, IReadOnlyDictionary<string, string> Values)
{
    public string Get(string key) => Values.TryGetValue(key, out var value) ? value.Trim() : string.Empty;
}

/// <summary>Müşteri Kartı Aktarım Şablonu kolonları (Logo Cloud Lite). Şablonda "Ad" iki kez geçer: ilki kart adı, ikincisi kişinin adı.</summary>
public static class PartyCardExcelColumns
{
    public const string Code = "Kod";
    public const string Category = "Kategori";
    public const string Name = "Ad";
    public const string Title = "Ünvan";
    public const string FirstName = "Ad#2";
    public const string LastName = "Soyad";
    public const string Currency = "Para Birimi";
    public const string Kind = "Müşteri Tipi";
    public const string TaxOffice = "Vergi Dairesi";
    public const string Vkn = "VKN";
    public const string Tckn = "TC Kimlik No";
    public const string OnlineReconciliation = "Online Mutabakat";
    public const string UsedOnInvoice = "Faturada Kullanılır";
    public const string AddressType = "Adres Tipi";
    public const string Country = "Ülke";
    public const string City = "İl";
    public const string District = "İlçe";
    public const string Neighbourhood = "Mahalle/Semt";
    public const string Street = "Cadde/Sokak";
    public const string BuildingNo = "Dış Kapı No";
    public const string DoorNo = "İç Kapı No";
    public const string FreeText = "Serbest Adres";
    public const string PostalCode = "Posta Kodu";
    public const string ContactType = "Temel İletişim Tipi";
    public const string ContactValue = "Temel İletişim Bilgisi";
    public const string PaymentTermDays = "Vade Gün";
    public const string ContactPerson = "Yetkili Kişi";
    public const string EInvoice = "E-Fatura";
    public const string EDespatch = "E-İrsaliye";

    /// <summary>Şablon sırası: (başlık, anahtar).</summary>
    public static readonly IReadOnlyList<(string Header, string Key)> Ordered =
    [
        ("Kod", Code), ("Kategori", Category), ("Ad", Name), ("Ünvan", Title), ("Ad", FirstName), ("Soyad", LastName),
        ("Para Birimi", Currency), ("Müşteri Tipi", Kind), ("Vergi Dairesi", TaxOffice), ("VKN", Vkn), ("TC Kimlik No", Tckn),
        ("Online Mutabakat", OnlineReconciliation), ("Faturada Kullanılır", UsedOnInvoice), ("Adres Tipi", AddressType),
        ("Ülke", Country), ("İl", City), ("İlçe", District), ("Mahalle/Semt", Neighbourhood), ("Cadde/Sokak", Street),
        ("Dış Kapı No", BuildingNo), ("İç Kapı No", DoorNo), ("Serbest Adres", FreeText), ("Posta Kodu", PostalCode),
        ("Temel İletişim Tipi", ContactType), ("Temel İletişim Bilgisi", ContactValue), ("Vade Gün", PaymentTermDays),
        ("Yetkili Kişi", ContactPerson), ("E-Fatura", EInvoice), ("E-İrsaliye", EDespatch)
    ];
}

public interface IPartyCardWorkbook
{
    byte[] CreateTemplate(bool suppliers);

    /// <summary>Başlık satırını şablona göre eşler; eksik kolon varsa <see cref="InvalidOperationException"/> atar.</summary>
    IReadOnlyList<PartyCardExcelRow> Read(byte[] content);
}
