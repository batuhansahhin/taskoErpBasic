using Tasko.Application.Auditing;
using Tasko.Application.Common.Logging;
using Tasko.Domain.Entities;
using Tasko.Infrastructure.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Tasko.Infrastructure.Logging;

/// <summary>
/// İşlem geçmişi yazıcısı. SaveChanges dışındaki olayları (giriş, çıkış, dışa aktarma) ve yakalayıcının commit
/// sonrası satırlarını taze scope üzerinden AuditLogs'a yazar; yazım hatası isteği bozmaz.
/// </summary>
public sealed class AuditTrail : IAuditTrail
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IAuditContext _context;
    private readonly TimeProvider _time;
    private readonly ILogger<AuditTrail> _logger;

    public AuditTrail(IServiceScopeFactory scopes, IAuditContext context, TimeProvider time, ILogger<AuditTrail> logger)
    {
        _scopes = scopes;
        _context = context;
        _time = time;
        _logger = logger;
    }

    public Task RecordAsync(
        string action,
        string module,
        string entityType,
        string? entityId,
        string? entityLabel,
        IReadOnlyList<AuditChange>? changes = null,
        string? actorId = null,
        string? actorName = null)
    {
        var log = New(_context, _time.GetUtcNow(), _context.CorrelationId ?? Guid.NewGuid().ToString("N"));
        log.Action = action;
        log.Module = module;
        log.EntityType = entityType;
        log.EntityId = EfSystemLogWriter.Clip(entityId, AuditLog.EntityIdMaxLength);
        log.EntityLabel = AuditCatalog.Truncate(entityLabel, AuditCatalog.MaxLabelLength);
        log.Changes = AuditCatalog.Serialize(changes);
        if (actorId is not null || actorName is not null)
        {
            log.ActorId = EfSystemLogWriter.Clip(actorId, AuditLog.ActorIdMaxLength);
            log.ActorName = EfSystemLogWriter.Clip(actorName ?? AuditCatalog.SystemActor, AuditLog.ActorNameMaxLength);
        }

        return WriteAsync([log]);
    }

    /// <summary>Bağlamdaki kullanıcı, IP ve yol bilgisiyle boş bir satır üretir.</summary>
    internal static AuditLog New(IAuditContext context, DateTimeOffset now, string correlationId) => new()
    {
        CreatedAt = now,
        CorrelationId = EfSystemLogWriter.Clip(correlationId, AuditLog.CorrelationIdMaxLength)!,
        ActorId = EfSystemLogWriter.Clip(context.ActorId, AuditLog.ActorIdMaxLength),
        ActorName = EfSystemLogWriter.Clip(context.ActorName ?? AuditCatalog.SystemActor, AuditLog.ActorNameMaxLength),
        IpAddress = EfSystemLogWriter.Clip(context.IpAddress, AuditLog.IpAddressMaxLength),
        RequestPath = EfSystemLogWriter.Clip(context.RequestPath, AuditLog.RequestPathMaxLength)
    };

    internal async Task WriteAsync(IReadOnlyList<AuditLog> logs)
    {
        if (logs.Count == 0)
        {
            return;
        }

        try
        {
            await using var scope = _scopes.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            context.AuditLogs.AddRange(logs);
            await context.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "İşlem geçmişi yazılamadı ({Count} satır).", logs.Count);
        }
    }
}
