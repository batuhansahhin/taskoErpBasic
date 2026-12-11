namespace Tasko.Domain.Entities;

/// <summary>İşlem geçmişi satırı (AuditLogs): kim, ne zaman, hangi kayıtta neyi değiştirdi.</summary>
public class AuditLog
{
    public const int CorrelationIdMaxLength = 64;
    public const int ActorIdMaxLength = 450;
    public const int ActorNameMaxLength = 256;
    public const int ActionMaxLength = 32;
    public const int ModuleMaxLength = 64;
    public const int EntityTypeMaxLength = 128;
    public const int EntityIdMaxLength = 128;
    public const int EntityLabelMaxLength = 512;
    public const int IpAddressMaxLength = 64;
    public const int RequestPathMaxLength = 1024;

    public long Id { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Aynı istekte veya tek kaydetmede etkilenen satırları tek işlemde toplar.</summary>
    public string CorrelationId { get; set; } = string.Empty;

    /// <summary>Panel kullanıcısının Identity kimliği; sistem işlerinde boş.</summary>
    public string? ActorId { get; set; }

    /// <summary>İşlem anındaki kullanıcı adı; boşsa "Sistem".</summary>
    public string? ActorName { get; set; }

    /// <summary><see cref="AuditActions"/> değerlerinden biri.</summary>
    public string Action { get; set; } = AuditActions.Update;

    public string Module { get; set; } = string.Empty;

    public string EntityType { get; set; } = string.Empty;

    public string? EntityId { get; set; }

    public string? EntityLabel { get; set; }

    /// <summary>JSON: [{ field, label, old, new, masked }].</summary>
    public string? Changes { get; set; }

    public string? IpAddress { get; set; }

    public string? RequestPath { get; set; }
}

public static class AuditActions
{
    public const string Create = "create";
    public const string Update = "update";
    public const string Delete = "delete";
    public const string Login = "login";
    public const string LoginFailed = "login_failed";
    public const string Logout = "logout";
    public const string Export = "export";

    /// <summary>Bir işlemde birden fazla farklı eylem varsa liste satırında kullanılır.</summary>
    public const string Mixed = "mixed";

    public static readonly IReadOnlyList<string> All = [Create, Update, Delete, Login, LoginFailed, Logout, Export];
}
