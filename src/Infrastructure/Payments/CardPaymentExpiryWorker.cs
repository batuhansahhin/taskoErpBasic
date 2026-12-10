using Tasko.Application.Sales.ChannelSales;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Tasko.Infrastructure.Payments;

/// <summary>Her dakika süresi dolan (30 dk) bekleyen kart ödemelerini kapatır ve siparişi iptal eder.</summary>
public class CardPaymentExpiryWorker : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    private readonly IServiceScopeFactory _scopes;
    private readonly TimeProvider _time;
    private readonly ILogger<CardPaymentExpiryWorker> _logger;

    public CardPaymentExpiryWorker(IServiceScopeFactory scopes, TimeProvider time, ILogger<CardPaymentExpiryWorker> logger)
    {
        _scopes = scopes;
        _time = time;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(Interval, stoppingToken);
                await using var scope = _scopes.CreateAsyncScope();
                var expiry = scope.ServiceProvider.GetRequiredService<CardPaymentExpiry>();
                var count = await expiry.ExpireAsync(_time.GetUtcNow() - CardPaymentExpiry.Timeout, stoppingToken);
                if (count > 0)
                {
                    _logger.LogInformation("{Count} kart ödemesi zaman aşımıyla iptal edildi.", count);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Kart ödemesi zaman aşımı taraması başarısız.");
            }
        }
    }
}
