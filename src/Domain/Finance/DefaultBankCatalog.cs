namespace Tasko.Domain.Finance;

/// <summary>
/// Türkiye'deki bankaların başlangıç listesi (Logo banka listesinden) ve 8 haneli SWIFT/BIC kodları (PO listesi).
/// EUROBANK TEKFEN (devrolmuş) ile KKTC bankaları ALBANK, CREDITWEST BANK, KOOPBANK için SWIFT boştur.
/// </summary>
public static class DefaultBankCatalog
{
    public static readonly DefaultBank[] Banks =
    [
        new("AKBANK", "AKBKTRIS", true),
        new("AKTİF BANK", "CAYTTRIS", true),
        new("ALBANK", null, true),
        new("ALBARAKA TÜRK", "BTFHTRIS", true),
        new("ALTERNATİF BANK", "ALFBTRIS", true),
        new("ANADOLUBANK", "ANDLTRIS", true),
        new("BURGAN BANK A.Ş", "TEKFTRIS", true),
        new("CİTİBANK", "CITITRIX", false),
        new("CREDITWEST BANK", null, true),
        new("DENİZBANK", "DENITRIS", true),
        new("EMLAK KATILIM", "EMKPTRIS", true),
        new("EUROBANK TEKFEN", null, false),
        new("FİBABANK A.Ş.", "FBHLTRIS", true),
        new("FİNANSBANK", "FNNBTRIS", true),
        new("GARANTİ BANKASI", "TGBATRIS", true),
        new("HALK BANKASI", "TRHBTR2A", true),
        new("HSBC BANK", "HSBCTRIX", true),
        new("ICBC BANK", "ICBKTRIS", true),
        new("ING BANK", "INGBTRIS", true),
        new("İŞ BANKASI", "ISBKTRIS", true),
        new("KOOPBANK", null, true),
        new("KUVEYTTÜRK", "KTEFTRIS", true),
        new("ODEABANK A.Ş.", "ODEATRIS", true),
        new("ŞEKERBANK", "SEKETRIS", true),
        new("TÜRKİYE EKONOMİ BANKASI", "TEBUTRIS", true),
        new("TÜRKİYE FİNANS KATILIM BANKASI", "AFKBTRIS", true),
        new("VAKIF KATILIM BANKASI A.Ş.", "VAKFTRIS", true),
        new("VAKIFBANK", "TVBATR2A", true),
        new("YAPI KREDİ BANKASI", "YAPITRIS", true),
        new("ZİRAAT BANKASI", "TCZBTR2A", true),
        new("ZİRAAT KATILIM", "ZKBATRIS", true)
    ];
}

public readonly record struct DefaultBank(string Name, string? SwiftCode, bool IsActive);
