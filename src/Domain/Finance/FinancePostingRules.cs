using System.Text.Json.Serialization;

namespace Tasko.Domain.Finance;

/// <summary>Satırın borç (Debit) veya alacak (Credit) tarafı.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum FinanceSide
{
    Debit = 1,
    Credit = 2
}

/// <summary>
/// Bir fiş tipinin işleme kuralı. Başlık satırı tek kasa/banka satırıdır ve <see cref="HeaderSide"/> tarafına yazılır;
/// detay satırları <see cref="DetailKinds"/> türlerinden olur ve karşı tarafa yazılır. Başlığı olmayan tiplerde
/// (virman, cari devir) her satır <see cref="DetailKinds"/> içinden, iki taraftan da olabilir.
/// </summary>
public sealed record FinancePostingRule(
    IReadOnlyList<FinanceAccountKind> HeaderKinds,
    FinanceSide? HeaderSide,
    IReadOnlyList<FinanceAccountKind> DetailKinds,
    bool RequiresBalance)
{
    public bool HasHeader => HeaderSide is not null;

    public FinanceSide? DetailSide => HeaderSide switch
    {
        FinanceSide.Debit => FinanceSide.Credit,
        FinanceSide.Credit => FinanceSide.Debit,
        _ => null
    };
}

/// <summary>
/// Finans fişi tiplerinin tek kural tablosu (stok fişindeki <c>DocumentPostingRules</c> kalıbı). Yeni tip buraya bir satır ekler;
/// tablo, aggregate veya ekran kopyalanmaz.
/// </summary>
public static class FinancePostingRules
{
    private static readonly FinanceAccountKind[] Parties = [FinanceAccountKind.Customer, FinanceAccountKind.Supplier];

    private static readonly FinanceAccountKind[] All =
        [FinanceAccountKind.Customer, FinanceAccountKind.Supplier, FinanceAccountKind.Cash, FinanceAccountKind.Bank];

    private static readonly Dictionary<FinanceDocumentType, FinancePostingRule> Rules = new()
    {
        [FinanceDocumentType.Collection] = new([FinanceAccountKind.Cash], FinanceSide.Debit, Parties, RequiresBalance: true),
        [FinanceDocumentType.Payment] = new([FinanceAccountKind.Cash], FinanceSide.Credit, Parties, RequiresBalance: true),
        [FinanceDocumentType.IncomingTransfer] = new([FinanceAccountKind.Bank], FinanceSide.Debit, Parties, RequiresBalance: true),
        [FinanceDocumentType.OutgoingTransfer] = new([FinanceAccountKind.Bank], FinanceSide.Credit, Parties, RequiresBalance: true),
        [FinanceDocumentType.Virement] = new([], null, All, RequiresBalance: true),
        [FinanceDocumentType.Opening] = new([], null, All, RequiresBalance: false),
        // Müşteri başlığı (Sprint 8.3): pazaryeri komisyon/kargo kesintisi pazaryeri carisinden düşülür.
        [FinanceDocumentType.Expense] = new(
            [FinanceAccountKind.Cash, FinanceAccountKind.Bank, FinanceAccountKind.Supplier, FinanceAccountKind.Customer], FinanceSide.Credit, [FinanceAccountKind.Expense], RequiresBalance: true),
        [FinanceDocumentType.ExpenseRefund] = new(
            [FinanceAccountKind.Cash, FinanceAccountKind.Bank, FinanceAccountKind.Supplier, FinanceAccountKind.Customer], FinanceSide.Debit, [FinanceAccountKind.Expense], RequiresBalance: true)
    };

    public static bool IsDefined(FinanceDocumentType type) => Rules.ContainsKey(type);

    public static FinancePostingRule For(FinanceDocumentType type) =>
        Rules.TryGetValue(type, out var rule)
            ? rule
            : throw new DocumentPostingException($"Finans fişi tipi için işleme kuralı yok: {type}.");

    /// <summary>Belge numarası serisi (<c>NumberSeriesCatalog</c> anahtarı).</summary>
    public static string NumberSeriesKey(FinanceDocumentType type) => type switch
    {
        FinanceDocumentType.Collection => "Collection",
        FinanceDocumentType.Payment => "SupplierPayment",
        FinanceDocumentType.IncomingTransfer => "BankIn",
        FinanceDocumentType.OutgoingTransfer => "BankOut",
        FinanceDocumentType.Virement => "Virement",
        FinanceDocumentType.Opening => "OpeningBalance",
        FinanceDocumentType.Expense => "Expense",
        FinanceDocumentType.ExpenseRefund => "ExpenseRefund",
        _ => throw new DocumentPostingException($"Finans fişi tipi için numara serisi yok: {type}.")
    };
}
