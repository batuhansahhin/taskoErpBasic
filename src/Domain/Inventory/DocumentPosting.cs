namespace ErpLite.Domain.Inventory;

public sealed record DocumentPosting(
    IReadOnlyList<StockLedgerEntry> StockEntries,
    IReadOnlyList<CurrentAccountLedgerEntry> CurrentAccountEntries);

public sealed record PostingEffect(bool AffectsStock, bool AffectsCurrentAccount, int StockSign);
