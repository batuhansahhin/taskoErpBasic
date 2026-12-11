using Tasko.Application.Common.Logging;
using Tasko.Domain.Entities;
using Tasko.Infrastructure.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Tasko.Infrastructure.Logging;

/// <summary>
/// SystemLogs yazıcısı (singleton). Her yazım taze bir scope ve DbContext ile yapılır; hatalı isteğin bozulmuş
/// bağlamı etkilenmez. İstek iptal edilse de yazılır; yazım hatası isteğe fırlatılmaz, yalnız konsola düşer.
/// </summary>
public sealed class EfSystemLogWriter : ISystemLogWriter
{
    private readonly IServiceScopeFactory _scopes;
    private readonly TimeProvider _time;
    private readonly ILogger<EfSystemLogWriter> _logger;

    public EfSystemLogWriter(IServiceScopeFactory scopes, TimeProvider time, ILogger<EfSystemLogWriter> logger)
    {
        _scopes = scopes;
        _time = time;
        _logger = logger;
    }

    public async Task WriteAsync(SystemLogEntry entry)
    {
        try
        {
            await using var scope = _scopes.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            context.SystemLogs.Add(new SystemLog
            {
                Level = entry.Level == SystemLogLevels.Warning ? SystemLogLevels.Warning : SystemLogLevels.Error,
                Message = Clip(string.IsNullOrWhiteSpace(entry.Message) ? "—" : entry.Message, SystemLog.MessageMaxLength)!,
                Exception = Clip(entry.Exception, SystemLog.ExceptionMaxLength),
                CreatedAt = _time.GetUtcNow(),
                UserId = Clip(entry.UserId, SystemLog.UserIdMaxLength),
                RequestPath = Clip(entry.RequestPath, SystemLog.RequestPathMaxLength),
                StatusCode = entry.StatusCode,
                Source = Clip(entry.Source, SystemLog.SourceMaxLength)
            });
            await context.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Sistem logu yazılamadı: {Level} {Message}", entry.Level, entry.Message);
        }
    }

    internal static string? Clip(string? text, int max) =>
        text is null || text.Length <= max ? text : text[..max];
}
