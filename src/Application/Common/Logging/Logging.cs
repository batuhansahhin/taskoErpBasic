namespace Tasko.Application.Common.Logging;

/// <summary>SystemLogs satırı; alanlar yazıcıda güvenli biçimde kırpılır.</summary>
public record SystemLogEntry(
    string Level,
    string Message,
    string? Exception = null,
    string? UserId = null,
    string? RequestPath = null,
    int? StatusCode = null,
    string? Source = null);

/// <summary>Hata ve uyarıyı ayrı bağlamla yazar; yazılamazsa isteği bozmaz, yalnız konsola düşer.</summary>
public interface ISystemLogWriter
{
    Task WriteAsync(SystemLogEntry entry);
}

/// <summary>İsteğin işlem geçmişi bağlamı: kim, hangi istek, hangi IP. HTTP dışında (arka plan) boş döner.</summary>
public interface IAuditContext
{
    /// <summary>Aynı istekteki tüm satırları gruplar; HTTP dışında null (her kaydetme yeni işlem).</summary>
    string? CorrelationId { get; }

    string? ActorId { get; }

    string? ActorName { get; }

    string? IpAddress { get; }

    string? RequestPath { get; }
}

/// <summary>Alan değişikliği; hassas alanda değerler yazılmaz, <see cref="Masked"/> işaretlenir.</summary>
public record AuditChange(string Field, string Label, string? Old, string? New, bool Masked = false);

/// <summary>SaveChanges dışındaki olaylar (giriş, çıkış, dışa aktarma) için işlem geçmişi yazıcısı.</summary>
public interface IAuditTrail
{
    Task RecordAsync(
        string action,
        string module,
        string entityType,
        string? entityId,
        string? entityLabel,
        IReadOnlyList<AuditChange>? changes = null,
        string? actorId = null,
        string? actorName = null);
}
