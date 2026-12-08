using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Entities;
using Tasko.Infrastructure.Data;

namespace Tasko.Infrastructure.Marketplaces;

public class MarketplaceStockQueue : IMarketplaceStockQueue
{
    private readonly ApplicationDbContext _context;

    public MarketplaceStockQueue(ApplicationDbContext context)
    {
        _context = context;
    }

    public void QueueStock(int companyId, int warehouseId, int stockCardId, decimal availableQuantity)
    {
        _context.MarketplaceStockSyncs.Add(new MarketplaceStockSync
        {
            CompanyId = companyId,
            WarehouseId = warehouseId,
            StockCardId = stockCardId,
            Quantity = availableQuantity,
            Status = MarketplaceStockSync.Queued
        });
    }
}
