using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Common.Interfaces;

public interface IMarketplaceProvider
{
    SalesChannel Channel { get; }

    Task<MarketplaceConnectionResult> TestConnectionAsync(MarketplaceCredential credential, CancellationToken cancellationToken);

    Task<IReadOnlyList<MarketplacePulledOrder>> PullOrdersAsync(MarketplaceCredential credential, DateTimeOffset since, CancellationToken cancellationToken);

    Task PushStockAsync(MarketplaceCredential credential, IReadOnlyList<MarketplaceStockPush> items, CancellationToken cancellationToken);
}

public interface IMarketplaceStockQueue
{
    void QueueStock(int companyId, int warehouseId, int stockCardId, decimal availableQuantity);
}

public interface IMarketplaceSyncService
{
    Task SyncActiveAsync(CancellationToken cancellationToken);

    Task<MarketplaceSyncResult> SyncCredentialAsync(int credentialId, CancellationToken cancellationToken);

    Task<MarketplaceConnectionResult> TestAsync(int credentialId, CancellationToken cancellationToken);
}

public record MarketplaceConnectionResult(bool Succeeded, string Message);

public record MarketplaceSyncResult(int Pulled, int Ingested, int StockPushed, bool Succeeded, string? Message);

public record MarketplacePulledOrder(
    string OrderNumber,
    DateOnly OrderDate,
    string CustomerName,
    string? City,
    string? District,
    string? CargoTrackingCode,
    MarketplaceOrderStatus Status,
    IReadOnlyList<MarketplacePulledLine> Lines);

public record MarketplacePulledLine(string ExternalBarcode, decimal Quantity);

public record MarketplaceStockPush(string Barcode, string? Sku, int Quantity, decimal? SalePrice);
