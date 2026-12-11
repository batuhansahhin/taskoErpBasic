using Tasko.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Tasko.Infrastructure.Logging;

/// <summary>"SystemLogCleanup" ayarları: hata/uyarı ve işlem geçmişi saklama süreleri.</summary>
public sealed class SystemLogCleanupOptions
{
    public const string SectionName = "SystemLogCleanup";

    public bool Enabled { get; set; } = true;

    public int IntervalMinutes { get; set; } = 1440;

    public int RetentionDays { get; set; } = 14;

    public int AuditRetentionDays { get; set; } = 180;

    public bool RunOnStartup { get; set; } = true;
}

/// <summary>Saklama süresi dolan SystemLogs ve AuditLogs satırlarını kalıcı siler (varsayılan günde bir).</summary>
public sealed class LogCleanupBackgroundService : BackgroundService
{
    private static readonly TimeSpan StartupDelay = TimeSpan.FromSeconds(8);

    private readonly IServiceScopeFactory _scopes;
    private readonly IOptionsMonitor<SystemLogCleanupOptions> _options;
    private readonly TimeProvider _time;
    private readonly ILogger<LogCleanupBackgroundService> _logger;

    public LogCleanupBackgroundService(
        IServiceScopeFactory scopes,
        IOptionsMonitor<SystemLogCleanupOptions> options,
        TimeProvider time,
        ILogger<LogCleanupBackgroundService> logger)
    {
        _scopes = scopes;
        _options = options;
        _time = time;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            if (_options.CurrentValue.RunOnStartup)
            {
                await Task.Delay(StartupDelay, _time, stoppingToken);
                await RunOnceAsync(stoppingToken);
            }

            while (!stoppingToken.IsCancellationRequested)
            {
                var minutes = Math.Clamp(_options.CurrentValue.IntervalMinutes, 1, 1440);
                await Task.Delay(TimeSpan.FromMinutes(minutes), _time, stoppingToken);
                await RunOnceAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    /// <summary>Bir temizlik turu; silinen (sistem, işlem geçmişi) satır sayısını döner.</summary>
    public async Task<(int SystemLogs, int AuditLogs)> RunOnceAsync(CancellationToken cancellationToken)
    {
        var options = _options.CurrentValue;
        if (!options.Enabled)
        {
            return (0, 0);
        }

        try
        {
            await using var scope = _scopes.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var now = _time.GetUtcNow();
            var systemCutoff = now.AddDays(-Math.Clamp(options.RetentionDays, 1, 3650));
            var auditCutoff = now.AddDays(-Math.Clamp(options.AuditRetentionDays, 1, 3650));
            var systemLogs = await context.SystemLogs.Where(log => log.CreatedAt < systemCutoff).ExecuteDeleteAsync(cancellationToken);
            var auditLogs = await context.AuditLogs.Where(log => log.CreatedAt < auditCutoff).ExecuteDeleteAsync(cancellationToken);
            if (systemLogs + auditLogs > 0)
            {
                _logger.LogInformation("Log temizliği: {SystemLogs} sistem logu, {AuditLogs} işlem geçmişi satırı silindi.", systemLogs, auditLogs);
            }

            return (systemLogs, auditLogs);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Log temizliği çalışmadı.");
            return (0, 0);
        }
    }
}
