using System.Text.RegularExpressions;
using Tasko.Application.Common.Exceptions;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using IValidatorOf = FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.Infrastructure.Marketplaces;

public class MarketplaceSyncService : IMarketplaceSyncService
{
    private const string RateLimitMessage = "Pazaryeri istek limiti nedeniyle 10 dakika bekleme moduna alındı";

    private readonly IApplicationDbContext _context;
    private readonly IEnumerable<IMarketplaceProvider> _providers;
    private readonly IServiceScopeFactory _scopes;
    private readonly TimeProvider _timeProvider;

    public MarketplaceSyncService(
        IApplicationDbContext context,
        IEnumerable<IMarketplaceProvider> providers,
        IServiceScopeFactory scopes,
        TimeProvider timeProvider)
    {
        _context = context;
        _providers = providers;
        _scopes = scopes;
        _timeProvider = timeProvider;
    }

    public async Task SyncActiveAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var credentialIds = await _context.MarketplaceCredentials
            .AsNoTracking()
            .Where(item => item.IsActive && item.NextSyncAt != null && item.NextSyncAt <= now)
            .Select(item => item.Id)
            .ToListAsync(cancellationToken);
        var failed = false;
        foreach (var credentialId in credentialIds)
        {
            var result = await SyncCredentialAsync(credentialId, markQueue: false, cancellationToken);
            failed |= !result.Succeeded;
        }

        if (!failed && credentialIds.Count > 0)
        {
            await MarkQueueSyncedAsync(cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);
        }
    }

    public Task<MarketplaceSyncResult> SyncCredentialAsync(int credentialId, CancellationToken cancellationToken)
    {
        return SyncCredentialAsync(credentialId, markQueue: true, cancellationToken);
    }

    public async Task<MarketplaceConnectionResult> TestAsync(int credentialId, CancellationToken cancellationToken)
    {
        var credential = await RequireCredentialAsync(credentialId, cancellationToken);
        var provider = Provider(credential.Channel);
        var result = await provider.TestConnectionAsync(credential, cancellationToken);
        var rateLimited = !result.Succeeded && IsRateLimited(result.Message);
        var friendly = result.Succeeded
            ? result.Message
            : rateLimited
                ? RateLimitMessage
                : MarketplaceErrorTranslator.Translate(result.Message);
        if (rateLimited)
        {
            PauseForRateLimit(credential);
        }

        WriteLog(credential, MarketplaceOperationType.ConnectionTest, result.Succeeded, friendly, result.Succeeded ? null : result.Message);
        await _context.SaveChangesAsync(cancellationToken);
        return new MarketplaceConnectionResult(result.Succeeded, friendly);
    }

    private async Task<MarketplaceSyncResult> SyncCredentialAsync(int credentialId, bool markQueue, CancellationToken cancellationToken)
    {
        var credential = await _context.MarketplaceCredentials
            .SingleOrDefaultAsync(item => item.Id == credentialId, cancellationToken);
        if (credential is null)
        {
            return new MarketplaceSyncResult(0, 0, 0, false, "Pazaryeri ayarı yok.");
        }

        var since = credential.LastOrderSyncAt ?? _timeProvider.GetUtcNow().AddDays(-1);
        IReadOnlyList<MarketplacePulledOrder> orders;
        IMarketplaceProvider provider;
        try
        {
            provider = Provider(credential.Channel);
            orders = await provider.PullOrdersAsync(credential, since, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return await FailAsync(credential, MarketplaceOperationType.OrderPull, 0, 0, 0, MarketplaceErrorTranslator.Translate(ex), ex.Message, cancellationToken);
        }

        var ingested = 0;
        var errors = new List<string>();
        foreach (var order in orders)
        {
            if (order.Lines.Count == 0 || string.IsNullOrWhiteSpace(order.OrderNumber))
            {
                continue;
            }

            try
            {
                await using var scope = _scopes.CreateAsyncScope();
                // Arka plan senkronu kullanıcısızdır: rol kontrollü MediatR yolu yerine ingest servisi doğrudan çağrılır.
                var ingestion = scope.ServiceProvider.GetRequiredService<IMarketplaceOrderIngestion>();
                var validator = scope.ServiceProvider.GetRequiredService<IValidatorOf.IValidator<IngestMarketplaceOrderCommand>>();
                var command = new IngestMarketplaceOrderCommand
                {
                    OrderNumber = order.OrderNumber,
                    Channel = credential.Channel,
                    OrderDate = order.OrderDate,
                    CustomerName = string.IsNullOrWhiteSpace(order.CustomerName) ? "Pazaryeri Müşterisi" : order.CustomerName,
                    City = order.City,
                    District = order.District,
                    CargoTrackingCode = order.CargoTrackingCode,
                    RemoteStatus = order.Status,
                    Lines = order.Lines.Select(line => new MarketplaceOrderLineInput
                    {
                        ExternalBarcode = line.ExternalBarcode,
                        Quantity = line.Quantity
                    }).ToList()
                };
                var validation = await validator.ValidateAsync(command, cancellationToken);
                if (!validation.IsValid)
                {
                    throw new Tasko.Application.Common.Exceptions.ValidationException(validation.Errors);
                }

                var result = await ingestion.IngestAsync(command, cancellationToken);
                if (result.Id > 0)
                {
                    ingested++;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                errors.Add($"{order.OrderNumber}: {Describe(ex)}");
            }
        }

        if (errors.Count > 0)
        {
            var detail = string.Join(" | ", errors);
            return await FailAsync(credential, MarketplaceOperationType.OrderPull, orders.Count, ingested, 0, MarketplaceErrorTranslator.Translate(detail), detail, cancellationToken);
        }

        credential.LastOrderSyncAt = _timeProvider.GetUtcNow();
        IReadOnlyList<MarketplaceStockPush> pushes;
        try
        {
            pushes = await PushStockUpdatesAsync(credential, provider, cancellationToken);

            credential.LastStockSyncAt = _timeProvider.GetUtcNow();
            credential.LastErrorMessage = null;
            if (markQueue && await OtherActiveCredentialsAsync(credential.Id, cancellationToken) == 0)
            {
                await MarkQueueSyncedAsync(cancellationToken);
            }

            var friendly = MarketplaceErrorTranslator.SyncSucceeded(ingested, pushes.Count);
            ScheduleNext(credential);
            WriteLog(credential, MarketplaceOperationType.OrderPull, true, friendly, null);
            await _context.SaveChangesAsync(cancellationToken);
            return new MarketplaceSyncResult(orders.Count, ingested, pushes.Count, true, friendly);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return await FailAsync(credential, MarketplaceOperationType.StockPush, orders.Count, ingested, 0, MarketplaceErrorTranslator.Translate(ex), ex.Message, cancellationToken);
        }
    }

    private async Task<IReadOnlyList<MarketplaceStockPush>> PushStockUpdatesAsync(
        MarketplaceCredential credential,
        IMarketplaceProvider provider,
        CancellationToken cancellationToken)
    {
        var pushes = await BuildPushesAsync(credential, cancellationToken);
        if (pushes.Count == 0)
        {
            return pushes;
        }

        await provider.PushStockAsync(credential, pushes, cancellationToken);
        await StampMappingsAsync(credential, pushes, cancellationToken);
        return pushes;
    }

    private async Task<IReadOnlyList<MarketplaceStockPush>> BuildPushesAsync(MarketplaceCredential credential, CancellationToken cancellationToken)
    {
        var queued = await _context.MarketplaceStockSyncs
            .Where(item => item.CompanyId == credential.CompanyId && item.Status == MarketplaceStockSync.Queued)
            .ToListAsync(cancellationToken);
        if (queued.Count == 0)
        {
            return [];
        }

        var changed = queued.Select(item => item.StockCardId).Distinct().ToList();
        var warehouseId = queued.OrderBy(item => item.Id).Last().WarehouseId;
        var mappings = await _context.MarketplaceProductMappings
            .Where(item => item.CompanyId == credential.CompanyId && item.Channel == credential.Channel)
            .ToListAsync(cancellationToken);
        var bundleIds = await _context.ProductBundleItems
            .Where(item => item.CompanyId == credential.CompanyId && changed.Contains(item.ComponentStockCardId))
            .Select(item => item.BundleStockCardId)
            .Distinct()
            .ToListAsync(cancellationToken);
        var relevant = mappings
            .Where(item => changed.Contains(item.StockCardId) || bundleIds.Contains(item.StockCardId))
            .ToList();
        if (relevant.Count == 0)
        {
            return [];
        }

        var cardIds = relevant.Select(item => item.StockCardId).Distinct().ToList();
        var cards = await _context.StockCards
            .Where(item => cardIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, cancellationToken);
        var prices = await _context.ProductChannelPrices
            .Where(item => item.CompanyId == credential.CompanyId && item.Channel == credential.Channel && item.IsActive && cardIds.Contains(item.StockCardId))
            .ToDictionaryAsync(item => item.StockCardId, cancellationToken);
        var balances = await _context.StockBalances
            .Where(item => item.CompanyId == credential.CompanyId && item.WarehouseId == warehouseId)
            .ToListAsync(cancellationToken);
        var recipes = await _context.ProductBundleItems
            .Where(item => cardIds.Contains(item.BundleStockCardId))
            .ToListAsync(cancellationToken);
        var pushes = new List<MarketplaceStockPush>();
        foreach (var mapping in relevant)
        {
            if (!cards.TryGetValue(mapping.StockCardId, out var card))
            {
                continue;
            }

            var quantity = card.IsBundle
                ? SellableSets(recipes.Where(item => item.BundleStockCardId == card.Id).ToList(), balances)
                : balances.FirstOrDefault(item => item.StockCardId == card.Id)?.Quantity ?? 0;
            prices.TryGetValue(card.Id, out var price);
            var whole = (int)Math.Clamp(decimal.Floor(Math.Max(0, quantity)), 0, int.MaxValue);
            if (mapping.LastSyncedQuantity == whole)
            {
                continue;
            }

            pushes.Add(new MarketplaceStockPush(mapping.ExternalBarcode, mapping.ExternalSku, whole, price?.SalePrice));
        }

        return pushes;
    }

    private static decimal SellableSets(IReadOnlyList<ProductBundleItem> recipe, IReadOnlyList<StockBalance> balances)
    {
        if (recipe.Count == 0)
        {
            return 0;
        }

        return recipe.Min(item =>
        {
            var have = balances.FirstOrDefault(balance => balance.StockCardId == item.ComponentStockCardId)?.Quantity ?? 0;
            return item.Quantity == 0 ? 0 : Math.Floor(have / item.Quantity);
        });
    }

    private async Task StampMappingsAsync(MarketplaceCredential credential, IReadOnlyList<MarketplaceStockPush> pushes, CancellationToken cancellationToken)
    {
        var barcodes = pushes.Select(item => item.Barcode).ToList();
        var mappings = await _context.MarketplaceProductMappings
            .Where(item => item.CompanyId == credential.CompanyId && item.Channel == credential.Channel && barcodes.Contains(item.ExternalBarcode))
            .ToListAsync(cancellationToken);
        var now = _timeProvider.GetUtcNow();
        foreach (var mapping in mappings)
        {
            var push = pushes.First(item => item.Barcode == mapping.ExternalBarcode);
            mapping.LastSyncedQuantity = push.Quantity;
            mapping.LastSyncAt = now;
            mapping.SyncStatus = MarketplaceSyncStatus.Synced;
        }
    }

    private async Task MarkQueueSyncedAsync(CancellationToken cancellationToken)
    {
        var queued = await _context.MarketplaceStockSyncs
            .Where(item => item.Status == MarketplaceStockSync.Queued)
            .ToListAsync(cancellationToken);
        foreach (var item in queued)
        {
            item.Status = MarketplaceStockSync.Synced;
        }
    }

    private async Task<int> OtherActiveCredentialsAsync(int credentialId, CancellationToken cancellationToken)
    {
        return await _context.MarketplaceCredentials
            .CountAsync(item => item.IsActive && item.Id != credentialId, cancellationToken);
    }

    private async Task<MarketplaceCredential> RequireCredentialAsync(int credentialId, CancellationToken cancellationToken)
    {
        return await _context.MarketplaceCredentials
            .SingleOrDefaultAsync(item => item.Id == credentialId, cancellationToken)
            ?? throw new ValidationException([new FluentValidation.Results.ValidationFailure("credentialId", "Pazaryeri ayarı yok.")]);
    }

    private void WriteLog(
        MarketplaceCredential credential,
        MarketplaceOperationType operation,
        bool success,
        string friendly,
        string? technical)
    {
        _context.IntegrationLogs.Add(new IntegrationLog
        {
            CompanyId = credential.CompanyId,
            MarketplaceCredentialId = credential.Id,
            CreatedAt = _timeProvider.GetUtcNow(),
            Channel = credential.Channel,
            StoreName = credential.StoreName,
            OperationType = operation,
            IsSuccess = success,
            FriendlyMessage = Trim(friendly, 500),
            TechnicalDetail = string.IsNullOrWhiteSpace(technical) ? null : Trim(technical, 4000)
        });
    }

    private void ScheduleNext(MarketplaceCredential credential)
    {
        var minutes = credential.SyncIntervalMinutes is 2 or 3 or 5 or 10 or 15 ? credential.SyncIntervalMinutes : 5;
        credential.NextSyncAt = _timeProvider.GetUtcNow().UtcDateTime.AddMinutes(minutes);
    }

    private void PauseForRateLimit(MarketplaceCredential credential)
    {
        credential.NextSyncAt = _timeProvider.GetUtcNow().UtcDateTime.AddMinutes(10);
    }

    private static bool IsRateLimited(string? message)
    {
        return !string.IsNullOrWhiteSpace(message)
            && Regex.IsMatch(message, @"(?:HTTP|Pazaryeri yanıtı)\s+429\b", RegexOptions.IgnoreCase);
    }

    private static string Trim(string value, int length) => value.Length <= length ? value : value[..length];

    private IMarketplaceProvider Provider(SalesChannel channel)
    {
        return _providers.SingleOrDefault(item => item.Channel == channel)
            ?? throw new ValidationException([new FluentValidation.Results.ValidationFailure("channel", "Pazaryeri adaptörü yok.")]);
    }

    private async Task<MarketplaceSyncResult> FailAsync(
        MarketplaceCredential credential,
        MarketplaceOperationType operation,
        int pulled,
        int ingested,
        int pushed,
        string friendly,
        string? technical,
        CancellationToken cancellationToken)
    {
        if (IsRateLimited(technical))
        {
            friendly = RateLimitMessage;
            PauseForRateLimit(credential);
        }
        else
        {
            if (operation == MarketplaceOperationType.OrderPull)
            {
                friendly = $"Sipariş çekilemedi: {friendly}";
            }
            else if (operation == MarketplaceOperationType.StockPush)
            {
                friendly = $"Stok gönderilemedi: {friendly}";
            }

            ScheduleNext(credential);
        }

        credential.LastErrorMessage = Trim(friendly, 500);
        WriteLog(credential, operation, false, friendly, technical);
        await _context.SaveChangesAsync(cancellationToken);
        return new MarketplaceSyncResult(pulled, ingested, pushed, false, credential.LastErrorMessage);
    }

    private static string Describe(Exception exception)
    {
        if (exception is ValidationException application)
        {
            var text = string.Join(" ", application.Errors.SelectMany(pair => pair.Value));
            if (!string.IsNullOrWhiteSpace(text))
            {
                return text;
            }
        }

        if (exception is FluentValidation.ValidationException fluent)
        {
            var text = string.Join(" ", fluent.Errors.Select(error => error.ErrorMessage));
            if (!string.IsNullOrWhiteSpace(text))
            {
                return text;
            }
        }

        return exception.Message;
    }
}
