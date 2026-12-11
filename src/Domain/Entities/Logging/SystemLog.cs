namespace Tasko.Domain.Entities;

/// <summary>Operasyonel hata ve uyarı kaydı (SystemLogs). Yalnız <see cref="SystemLogLevels"/> seviyeleri yazılır.</summary>
public class SystemLog
{
    public const int MessageMaxLength = 4000;
    public const int ExceptionMaxLength = 16000;
    public const int UserIdMaxLength = 450;
    public const int RequestPathMaxLength = 1024;
    public const int SourceMaxLength = 256;

    public long Id { get; set; }

    public string Level { get; set; } = SystemLogLevels.Error;

    public string Message { get; set; } = string.Empty;

    public string? Exception { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string? UserId { get; set; }

    public string? RequestPath { get; set; }

    public int? StatusCode { get; set; }

    /// <summary>Kaynak veya hata türü (ValidationException, BusinessRuleResponse...).</summary>
    public string? Source { get; set; }
}

public static class SystemLogLevels
{
    public const string Error = "Error";
    public const string Warning = "Warning";
}
