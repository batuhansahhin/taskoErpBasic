using System.Data.Common;
using Tasko.Application.Auditing;
using Tasko.Application.Common.Logging;
using Tasko.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Tasko.Infrastructure.Logging;

/// <summary>
/// İşlem geçmişini SaveChanges'ten otomatik üretir. Kaydetme öncesi eklenen, değişen ve silinen kayıtları toplar;
/// kaydetme başarılı olunca yazar. Açık transaction varsa commit'i bekler, geri alınırsa satırları atar.
/// Hariç türler, teknik alanlar ve hassas alan maskesi <see cref="AuditCatalog"/> kurallarındadır.
/// </summary>
public sealed class AuditTrailInterceptor : SaveChangesInterceptor, IDbTransactionInterceptor
{
    private readonly AuditTrail _trail;
    private readonly IAuditContext _audit;
    private readonly TimeProvider _time;
    private readonly List<Pending> _pending = [];
    private readonly List<AuditLog> _awaitingCommit = [];

    public AuditTrailInterceptor(AuditTrail trail, IAuditContext audit, TimeProvider time)
    {
        _trail = trail;
        _audit = audit;
        _time = time;
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Capture(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Capture(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        Complete(eventData.Context)?.GetAwaiter().GetResult();
        return base.SavedChanges(eventData, result);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        if (Complete(eventData.Context) is { } write)
        {
            await write;
        }

        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        _pending.Clear();
        base.SaveChangesFailed(eventData);
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        _pending.Clear();
        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    public void TransactionCommitted(DbTransaction transaction, TransactionEndEventData eventData) =>
        Flush()?.GetAwaiter().GetResult();

    public Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default) =>
        Flush() ?? Task.CompletedTask;

    public void TransactionRolledBack(DbTransaction transaction, TransactionEndEventData eventData) => _awaitingCommit.Clear();

    public Task TransactionRolledBackAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        _awaitingCommit.Clear();
        return Task.CompletedTask;
    }

    public void TransactionFailed(DbTransaction transaction, TransactionErrorEventData eventData) => _awaitingCommit.Clear();

    public Task TransactionFailedAsync(DbTransaction transaction, TransactionErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        _awaitingCommit.Clear();
        return Task.CompletedTask;
    }

    private void Capture(DbContext? context)
    {
        _pending.Clear();
        if (context is null)
        {
            return;
        }

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
            {
                continue;
            }

            var typeName = AuditCatalog.TypeName(entry.Metadata.ClrType);
            if (AuditCatalog.IsExcluded(typeName))
            {
                continue;
            }

            var action = entry.State switch
            {
                EntityState.Added => AuditActions.Create,
                EntityState.Deleted => AuditActions.Delete,
                _ => AuditActions.Update
            };
            var changes = action == AuditActions.Delete ? [] : Changes(entry, action);
            if (action == AuditActions.Update && changes.Count == 0)
            {
                continue;
            }

            var values = action == AuditActions.Delete ? entry.OriginalValues : entry.CurrentValues;
            var label = AuditCatalog.Label(field => entry.Metadata.FindProperty(field) is { } property ? values[property] : null);
            _pending.Add(new Pending(entry, action, typeName, changes, label, action == AuditActions.Create ? null : Key(entry)));
        }
    }

    private static List<AuditChange> Changes(EntityEntry entry, string action)
    {
        var changes = new List<AuditChange>();
        foreach (var property in entry.Properties)
        {
            var name = property.Metadata.Name;
            if (AuditCatalog.SkippedFields.Contains(name) || property.Metadata.IsPrimaryKey())
            {
                continue;
            }

            var current = property.CurrentValue;
            object? original = null;
            if (action == AuditActions.Create)
            {
                if (current is null || current is string { Length: 0 })
                {
                    continue;
                }
            }
            else
            {
                original = property.OriginalValue;
                if (!property.IsModified || Equals(original, current))
                {
                    continue;
                }
            }

            changes.Add(AuditCatalog.IsSensitive(name)
                ? new AuditChange(name, name, null, null, Masked: true)
                : new AuditChange(name, name, AuditCatalog.Format(original), AuditCatalog.Format(current)));
        }

        return changes;
    }

    private static string? Key(EntityEntry entry)
    {
        var key = entry.Metadata.FindPrimaryKey();
        return key is null ? null : string.Join("/", key.Properties.Select(property => entry.Property(property.Name).CurrentValue));
    }

    private Task? Complete(DbContext? context)
    {
        if (_pending.Count == 0)
        {
            return null;
        }

        var correlation = _audit.CorrelationId ?? Guid.NewGuid().ToString("N");
        var now = _time.GetUtcNow();
        var logs = _pending.Select(item =>
        {
            var log = AuditTrail.New(_audit, now, correlation);
            log.Action = item.Action;
            log.Module = AuditCatalog.ModuleOf(item.TypeName);
            log.EntityType = item.TypeName;
            log.EntityId = EfSystemLogWriter.Clip(item.EntityId ?? Key(item.Entry), AuditLog.EntityIdMaxLength);
            log.EntityLabel = item.Label;
            log.Changes = AuditCatalog.Serialize(item.Changes);
            return log;
        }).ToList();
        _pending.Clear();

        // Açık transaction içinde kaydedilen satırlar commit'e kadar bekler; geri alınan işlem iz bırakmaz.
        if (context?.Database.CurrentTransaction is not null)
        {
            _awaitingCommit.AddRange(logs);
            return null;
        }

        return _trail.WriteAsync(logs);
    }

    private Task? Flush()
    {
        if (_awaitingCommit.Count == 0)
        {
            return null;
        }

        var logs = _awaitingCommit.ToList();
        _awaitingCommit.Clear();
        return _trail.WriteAsync(logs);
    }

    private sealed record Pending(EntityEntry Entry, string Action, string TypeName, List<AuditChange> Changes, string? Label, string? EntityId);
}
