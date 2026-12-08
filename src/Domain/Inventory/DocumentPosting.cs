namespace Tasko.Domain.Inventory;

public sealed record DocumentPosting(
    IReadOnlyList<StockLedgerEntry> StockEntries);

public sealed record PostingEffect(bool AffectsStock, bool AffectsCurrentAccount, int StockSign);
