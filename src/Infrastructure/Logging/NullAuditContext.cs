using Tasko.Application.Common.Logging;

namespace Tasko.Infrastructure.Logging;

/// <summary>HTTP dışı bağlam (arka plan servisi, kurulum): kullanıcı "Sistem", her kaydetme ayrı işlem.</summary>
public sealed class NullAuditContext : IAuditContext
{
    public string? CorrelationId => null;

    public string? ActorId => null;

    public string? ActorName => null;

    public string? IpAddress => null;

    public string? RequestPath => null;
}
