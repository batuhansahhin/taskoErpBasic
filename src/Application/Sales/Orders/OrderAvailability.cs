using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.Orders;

internal sealed record OrderStockRow(int StockCardId, string Code, string Name, string? Barcode, decimal NetQuantity, bool IsBundle);

internal static class OrderAvailability
{
    public static async Task<IReadOnlyList<OrderStockRow>> ListAsync(
        IApplicationDbContext context,
        int companyId,
        CancellationToken cancellationToken)
    {
        var warehouseId = await context.Warehouses
            .Where(item => item.CompanyId == companyId)
            .OrderBy(item => item.Code)
            .Select(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        var cards = await context.StockCards
            .AsNoTracking()
            .Where(item => item.CompanyId == companyId && item.IsActive)
            .OrderBy(item => item.Code)
            .ToListAsync(cancellationToken);
        var balances = await context.StockBalances
            .AsNoTracking()
            .Where(item => item.CompanyId == companyId && item.WarehouseId == warehouseId)
            .ToListAsync(cancellationToken);
        var committed = await (
            from line in context.StockDocumentLines.AsNoTracking()
            join document in context.StockDocuments.AsNoTracking() on line.StockDocumentId equals document.Id
            where document.CompanyId == companyId
                && document.WarehouseId == warehouseId
                && document.DocumentType == StockDocumentType.MarketplaceSale
                && document.Status == DocumentStatus.Draft
            group line by line.StockCardId
            into grouped
            select new { StockCardId = grouped.Key, Quantity = grouped.Sum(item => item.Quantity) })
            .ToDictionaryAsync(item => item.StockCardId, item => item.Quantity, cancellationToken);
        var recipes = await context.ProductBundleItems
            .AsNoTracking()
            .Where(item => item.CompanyId == companyId)
            .ToListAsync(cancellationToken);

        decimal Net(int stockCardId)
        {
            var onHand = balances.FirstOrDefault(item => item.StockCardId == stockCardId)?.Quantity ?? 0m;
            committed.TryGetValue(stockCardId, out var reserved);
            return onHand - reserved;
        }

        return cards.Select(card =>
        {
            decimal net;
            if (card.IsBundle)
            {
                var recipe = recipes.Where(item => item.BundleStockCardId == card.Id).ToList();
                net = recipe.Count == 0
                    ? 0m
                    : recipe.Min(item => item.Quantity <= 0 ? 0m : Math.Floor(Math.Max(0m, Net(item.ComponentStockCardId)) / item.Quantity));
            }
            else
            {
                net = Net(card.Id);
            }

            return new OrderStockRow(card.Id, card.Code, card.Name, card.Barcode, net, card.IsBundle);
        }).ToList();
    }
}
