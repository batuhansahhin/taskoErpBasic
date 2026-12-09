namespace Tasko.Domain.Finance;

/// <summary>
/// Türkiye'deki bankaların başlangıç listesi (Logo banka listesinden). SWIFT yalnız kaynakla doğrulananlar için yazılır;
/// kalanı boş bırakılır ve kullanıcı Banka Kartları ekranından girer.
/// </summary>
public static class DefaultBankCatalog
{
    public static readonly DefaultBank[] Banks =
    [
        new("AKBANK", "AKBKTRIS", true),
        new("AKTİF BANK", null, true),
        new("ALBANK", null, true),
        new("ALBARAKA TÜRK", null, true),
        new("ALTERNATİF BANK", null, true),
        new("ANADOLUBANK", null, true),
        new("BURGAN BANK A.Ş", null, true),
        new("CİTİBANK", null, false),
        new("CREDITWEST BANK", null, true),
        new("DENİZBANK", null, true),
        new("EMLAK KATILIM", null, true),
        new("EUROBANK TEKFEN", null, false),
        new("FİBABANK A.Ş.", null, true),
        new("FİNANSBANK", null, true),
        new("GARANTİ BANKASI", "TGBATRIS", true),
        new("HALK BANKASI", null, true),
        new("HSBC BANK", null, true),
        new("ICBC BANK", null, true),
        new("ING BANK", null, true),
        new("İŞ BANKASI", "ISBKTRIS", true),
        new("KOOPBANK", null, true),
        new("KUVEYTTÜRK", null, true),
        new("ODEABANK A.Ş.", null, true),
        new("ŞEKERBANK", null, true),
        new("TÜRKİYE EKONOMİ BANKASI", null, true),
        new("TÜRKİYE FİNANS KATILIM BANKASI", null, true),
        new("VAKIF KATILIM BANKASI A.Ş.", null, true),
        new("VAKIFBANK", "TVBATR2A", true),
        new("YAPI KREDİ BANKASI", "YAPITRIS", true),
        new("ZİRAAT BANKASI", null, true),
        new("ZİRAAT KATILIM", null, true)
    ];
}

public readonly record struct DefaultBank(string Name, string? SwiftCode, bool IsActive);
