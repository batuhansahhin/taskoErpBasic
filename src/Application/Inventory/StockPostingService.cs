using Tasko.Application.Common.Interfaces;
using Tasko.Application.Sales.Marketplace;
using Tasko.Application.Sales.Storefront;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Inventory;

namespace Tasko.Application.Inventory;

/// <summary>
/// Stok fişini işlemenin tek yolu (Sprint 2.1): belge tipine göre işaret kuralını seçer, stok defterine yazar,
/// bakiyeyi (RowVersion ile) günceller ve sayım kilidini uygular. Stok fişi, pazaryeri satış/iade
/// ve sayım bu servisi kullanır; bakiye başka yerden değiştirilmez. Cari yazımı servisin işi değildir.
/// Değişen eşlenmiş kartlar pazaryeri stok kuyruğuna burada düşer (Sprint 8.2).
/// </summary>
public interface IStockPostingService
{
    /// <exception cref="Tasko.Domain.Exceptions.DocumentPostingException">Belge kuralı veya stok kısıtı ihlal edilirse.</exception>
    Task<StockPostingResult> PostAsync(StockDocument document, CancellationToken cancellationToken);
}

public sealed record StockPostingResult(DocumentPosting Posting, IReadOnlyList<StockBalance> Balances);

public sealed class StockPostingService : IStockPostingService
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;
    private readonly IMarketplaceStockQueue _marketplaceQueue;

    public StockPostingService(IApplicationDbContext context, TimeProvider timeProvider, IMarketplaceStockQueue marketplaceQueue)
    {
        _context = context;
        _timeProvider = timeProvider;
        _marketplaceQueue = marketplaceQueue;
    }

    public async Task<StockPostingResult> PostAsync(StockDocument document, CancellationToken cancellationToken)
    {
        var posting = await WithoutServiceCardsAsync(Post(document, _timeProvider.GetUtcNow()), cancellationToken);
        _context.StockLedgerEntries.AddRange(posting.StockEntries);
        var balances = await ApplyBalancesAsync(document, posting, cancellationToken);
        await MarketplaceStockPublication.QueueAfterStockChangeAsync(_context, _marketplaceQueue, document.CompanyId, balances, cancellationToken);
        return new StockPostingResult(posting, balances);
    }

    /// <summary>Hizmet kartı satırları belgede kalır ama stok defterine ve bakiyeye yazılmaz.</summary>
    private async Task<DocumentPosting> WithoutServiceCardsAsync(DocumentPosting posting, CancellationToken cancellationToken)
    {
        var cardIds = posting.StockEntries.Select(entry => entry.StockCardId).Distinct().ToList();
        if (cardIds.Count == 0)
        {
            return posting;
        }

        var services = await _context.StockCards.AsNoTracking()
            .Where(card => cardIds.Contains(card.Id) && card.CardType == StockCardType.Service)
            .Select(card => card.Id)
            .ToListAsync(cancellationToken);
        return services.Count == 0
            ? posting
            : new DocumentPosting(posting.StockEntries.Where(entry => !services.Contains(entry.StockCardId)).ToList());
    }

    private static DocumentPosting Post(StockDocument document, DateTimeOffset postedAt)
    {
        if (document.DocumentType == StockDocumentType.Transfer)
        {
            return document.PostTransfer(postedAt);
        }

        if (document.DocumentType == StockDocumentType.CountDiff)
        {
            return document.PostCountDiff(postedAt);
        }

        var effect = DocumentPostingRules.For(document.DocumentType);
        if (document.MovementSign is int sign)
        {
            effect = sign == 0
                ? effect with { AffectsStock = false, StockSign = -1 }
                : effect with { StockSign = sign };
        }

        return document.Post(effect, postedAt);
    }

    private async Task<IReadOnlyList<StockBalance>> ApplyBalancesAsync(
        StockDocument document,
        DocumentPosting posting,
        CancellationToken cancellationToken)
    {
        await CountLock.EnsureAsync(_context, document, cancellationToken);
        var warehouseIds = posting.StockEntries.Select(entry => entry.WarehouseId).Distinct().ToList();
        var cardIds = posting.StockEntries.Select(entry => entry.StockCardId).Distinct().ToList();
        var balances = await _context.StockBalances
            .Where(balance => balance.CompanyId == document.CompanyId
                && warehouseIds.Contains(balance.WarehouseId)
                && cardIds.Contains(balance.StockCardId))
            .ToListAsync(cancellationToken);

        foreach (var entry in posting.StockEntries)
        {
            var balance = balances.SingleOrDefault(item =>
                item.WarehouseId == entry.WarehouseId && item.StockCardId == entry.StockCardId);
            if (balance is null)
            {
                balance = StockBalance.Open(document.CompanyId, entry.WarehouseId, entry.StockCardId);
                balances.Add(balance);
                _context.StockBalances.Add(balance);
            }

            balance.Apply(entry.Quantity, entry.UnitCost);
        }

        await B2CStockPublication.SyncAfterStockChangeAsync(_context, document.CompanyId, cardIds, cancellationToken);
        return balances;
    }
}
