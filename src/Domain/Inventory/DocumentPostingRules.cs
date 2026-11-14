namespace ErpLite.Domain.Inventory;

/// <summary>
/// Her stok fişi sayfası buraya bir satır ekler. Tablo, aggregate ve ekran kopyalanmaz.
/// Cari bayrağı true olan tipler bu aggregate'e yazılmaz; fatura kendi cari satırını üretir.
/// </summary>
public static class DocumentPostingRules
{
    private static readonly Dictionary<StockDocumentType, PostingEffect> Rules = new()
    {
        [StockDocumentType.ManualEntry] = new(AffectsStock: true, AffectsCurrentAccount: false, StockSign: 1)
    };

    public static bool IsDefined(StockDocumentType type) => Rules.ContainsKey(type);

    public static PostingEffect For(StockDocumentType type)
    {
        if (!Rules.TryGetValue(type, out var effect))
        {
            throw new DocumentPostingException($"Belge tipi için işleme kuralı yok: {type}.");
        }

        return effect;
    }

    public static string NumberPrefix(StockDocumentType type) => type switch
    {
        StockDocumentType.ManualEntry => "MG",
        _ => throw new DocumentPostingException($"Belge tipi için numara öneki yok: {type}.")
    };
}
