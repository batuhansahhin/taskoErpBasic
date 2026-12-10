using Tasko.Application.Common.Interfaces;
using Tasko.Application.Inventory;
using Tasko.Application.Inventory.StockEntries;
using Tasko.Application.Finance.FinanceDocuments;
using Tasko.Application.Parties;
using Tasko.Application.Sales.ChannelSales;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Exceptions;
using Tasko.Domain.Inventory;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Marketplace;

internal static class MarketplaceFulfillment
{
    public static bool ShipsOnArrival(SalesChannel channel, MarketplaceOrderStatus? remoteStatus)
    {
        return channel == SalesChannel.B2C || remoteStatus == MarketplaceOrderStatus.Shipped;
    }

    public static async Task EnsureAvailableAsync(
        IApplicationDbContext context,
        int companyId,
        int warehouseId,
        IReadOnlyDictionary<int, decimal> required,
        CancellationToken cancellationToken)
    {
        foreach (var item in required)
        {
            var onHand = await context.StockBalances
                .AsNoTracking()
                .Where(balance => balance.CompanyId == companyId && balance.WarehouseId == warehouseId && balance.StockCardId == item.Key)
                .Select(balance => (decimal?)balance.Quantity)
                .SingleOrDefaultAsync(cancellationToken) ?? 0m;
            var committed = await (
                from line in context.StockDocumentLines.AsNoTracking()
                join document in context.StockDocuments.AsNoTracking() on line.StockDocumentId equals document.Id
                where document.CompanyId == companyId
                    && document.WarehouseId == warehouseId
                    && document.DocumentType == StockDocumentType.MarketplaceSale
                    && document.Status == DocumentStatus.Draft
                    && line.StockCardId == item.Key
                select (decimal?)line.Quantity).SumAsync(cancellationToken) ?? 0m;
            if (item.Value > onHand - committed)
            {
                throw new ValidationException([new ValidationFailure("lines", "Satılabilir stok yetersiz.")]);
            }
        }
    }

    /// <summary>
    /// Sipariş satış belgesini işler (stok düşer) ve aynı transaction'da pazaryeri satışını cariye yazar (Sprint 8.1),
    /// pazaryerinin kesintisini masraf fişiyle cariden düşer (Sprint 8.3).
    /// Pazaryeri stok kuyruğu ve eşleme durumu StockPostingService içinde güncellenir (Sprint 8.2).
    /// </summary>
    public static async Task PostAsync(
        IApplicationDbContext context,
        IStockPostingService stockPosting,
        IPartyLedgerService ledger,
        IFinancePostingService financePosting,
        MarketplaceOrder order,
        StockDocument document,
        DateTimeOffset now,
        CancellationToken cancellationToken,
        bool useTransaction = true)
    {
        if (document.Status == DocumentStatus.Posted)
        {
            return;
        }

        if (useTransaction)
        {
            await context.ExecuteInTransactionAsync(
                ct => ApplyPostAsync(context, stockPosting, ledger, financePosting, order, document, now, ct),
                cancellationToken);
            return;
        }

        await ApplyPostAsync(context, stockPosting, ledger, financePosting, order, document, now, cancellationToken);
    }

    private static async Task ApplyPostAsync(
        IApplicationDbContext context,
        IStockPostingService stockPosting,
        IPartyLedgerService ledger,
        IFinancePostingService financePosting,
        MarketplaceOrder order,
        StockDocument document,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await stockPosting.PostAsync(document, cancellationToken);
        var firstSale = order.SaleRecordedAt is null;
        await ChannelSalePosting.RecordMarketplaceSaleAsync(context, ledger, order, now, cancellationToken);
        if (firstSale)
        {
            await MarketplaceSettlement.PostDeductionAsync(context, financePosting, order, document, now, cancellationToken);
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    public static async Task DiscardDraftAsync(IApplicationDbContext context, MarketplaceOrder order, CancellationToken cancellationToken)
    {
        order.Status = MarketplaceOrderStatus.Cancelled;
        if (order.StockDocumentId is int documentId)
        {
            var document = order.StockDocument ?? await context.StockDocuments
                .SingleAsync(item => item.Id == documentId, cancellationToken);
            if (document.Status == DocumentStatus.Draft)
            {
                order.StockDocumentId = null;
                order.StockDocument = null!;
                await context.SaveChangesAsync(cancellationToken);
                context.StockDocuments.Remove(document);
            }
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
