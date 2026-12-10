namespace Tasko.Domain.Inventory;

/// <summary>
/// Her stok fişi sayfası buraya bir satır ekler. Tablo, aggregate ve ekran kopyalanmaz.
/// Cari bayrağı true olan tipler bu aggregate'e yazılmaz; fatura kendi cari satırını üretir.
/// </summary>
public static class DocumentPostingRules
{
    private static readonly Dictionary<StockDocumentType, PostingEffect> Rules = new()
    {
        [StockDocumentType.ManualEntry] = new(AffectsStock: true, AffectsCurrentAccount: false, StockSign: 1),
        [StockDocumentType.ReturnIn] = new(AffectsStock: true, AffectsCurrentAccount: false, StockSign: 1),
        [StockDocumentType.WasteOut] = new(AffectsStock: true, AffectsCurrentAccount: false, StockSign: -1),
        [StockDocumentType.CountDiff] = new(AffectsStock: true, AffectsCurrentAccount: false, StockSign: 0),
        [StockDocumentType.MarketplaceSale] = new(AffectsStock: true, AffectsCurrentAccount: false, StockSign: -1),
        [StockDocumentType.B2BSale] = new(AffectsStock: true, AffectsCurrentAccount: false, StockSign: -1),
        [StockDocumentType.OpeningEntry] = new(AffectsStock: true, AffectsCurrentAccount: false, StockSign: 1),
        [StockDocumentType.Transfer] = new(AffectsStock: true, AffectsCurrentAccount: false, StockSign: -1),
        [StockDocumentType.ManualOut] = new(AffectsStock: true, AffectsCurrentAccount: false, StockSign: -1),
        [StockDocumentType.InternalConsumption] = new(AffectsStock: true, AffectsCurrentAccount: false, StockSign: -1),
        [StockDocumentType.OtherIn] = new(AffectsStock: true, AffectsCurrentAccount: false, StockSign: 1),
        [StockDocumentType.OtherOut] = new(AffectsStock: true, AffectsCurrentAccount: false, StockSign: -1),

        // Cari ve kasa/banka etkisi satış işlenirken cari defter ve finans fişiyle ayrıca yazılır.
        [StockDocumentType.StoreSale] = new(AffectsStock: true, AffectsCurrentAccount: false, StockSign: -1)
    };

    public static bool IsDefined(StockDocumentType type) => Rules.ContainsKey(type);

    /// <summary>Hizmet kartı yalnız mağaza satış fişinde satır olur; stok hareketi üretmez.</summary>
    public static bool AllowsServiceLines(StockDocumentType type) => type == StockDocumentType.StoreSale;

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
        StockDocumentType.ReturnIn => "IG",
        StockDocumentType.WasteOut => "FR",
        StockDocumentType.CountDiff => "SY",
        StockDocumentType.MarketplaceSale => "PZ",
        StockDocumentType.B2BSale => "BB",
        StockDocumentType.OpeningEntry => "DV",
        StockDocumentType.Transfer => "TR",
        StockDocumentType.ManualOut => "MC",
        StockDocumentType.InternalConsumption => "SR",
        StockDocumentType.OtherIn => "DG",
        StockDocumentType.OtherOut => "DC",
        StockDocumentType.StoreSale => "SF",
        _ => throw new DocumentPostingException($"Belge tipi için numara öneki yok: {type}.")
    };
}
