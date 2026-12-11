using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Tasko.Application.Common.Logging;
using Tasko.Domain.Entities;

namespace Tasko.Web.Infrastructure;

/// <summary>Web katmanının sistem logu yardımcıları; aynı isteğin iki kez loglanmasını bayrakla önler.</summary>
public static class SystemLogging
{
    /// <summary>İstek için SystemLogs satırı yazıldı; yanıt ara katmanı ikinci kez yazmaz.</summary>
    public const string WrittenItemKey = "Tasko.SystemLog.Written";

    public static bool IsWritten(HttpContext context) => context.Items.ContainsKey(WrittenItemKey);

    public static Task WriteAsync(HttpContext context, string level, string message, string? detail, int statusCode, string source)
    {
        context.Items[WrittenItemKey] = true;
        var writer = context.RequestServices.GetRequiredService<ISystemLogWriter>();
        return writer.WriteAsync(new SystemLogEntry(
            level,
            message,
            detail,
            context.User.FindFirstValue(ClaimTypes.NameIdentifier),
            context.Request.Path.Value,
            statusCode,
            source));
    }

    /// <summary>Doğrulama hatalarını "Alan: mesaj" satırlarına düzleştirir.</summary>
    public static string Flatten(IDictionary<string, string[]> errors)
    {
        var text = new StringBuilder();
        foreach (var (field, messages) in errors)
        {
            foreach (var message in messages)
            {
                text.Append(field).Append(": ").AppendLine(message);
            }
        }

        return text.ToString().TrimEnd();
    }
}

/// <summary>
/// Hata fırlatmadan 400/403/404/409/422 dönen <c>/api/*</c> yanıtlarını Uyarı olarak yazar (Source = BusinessRuleResponse).
/// Yanıt gövdesinden detail → title → message sırasıyla mesaj çıkarır. Hata yakalayıcının yazdığı istek tekrar yazılmaz;
/// <c>/api/system-logs</c> kendi kendini loglamaz. Hata yakalayıcıdan önce çalışır: onun yazdığı yanıtı da görür.
/// </summary>
public sealed class BusinessRuleResponseLoggingMiddleware
{
    private const int MaxBodyLength = 4000;
    private static readonly HashSet<int> LoggedStatuses = [400, 403, 404, 409, 422];

    private readonly RequestDelegate _next;

    public BusinessRuleResponseLoggingMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path;
        if (!path.StartsWithSegments("/api") || path.StartsWithSegments("/api/system-logs"))
        {
            await _next(context);
            return;
        }

        var original = context.Response.Body;
        await using var buffer = new MemoryStream();
        context.Response.Body = buffer;
        try
        {
            await _next(context);
        }
        finally
        {
            context.Response.Body = original;
        }

        if (LoggedStatuses.Contains(context.Response.StatusCode) && !SystemLogging.IsWritten(context))
        {
            var body = Read(buffer);
            await SystemLogging.WriteAsync(
                context,
                SystemLogLevels.Warning,
                Message(body) ?? $"HTTP {context.Response.StatusCode}",
                string.IsNullOrWhiteSpace(body) ? null : body,
                context.Response.StatusCode,
                "BusinessRuleResponse");
        }

        buffer.Position = 0;
        await buffer.CopyToAsync(original, context.RequestAborted);
    }

    private static string Read(MemoryStream buffer)
    {
        buffer.Position = 0;
        var length = (int)Math.Min(buffer.Length, MaxBodyLength);
        var bytes = new byte[length];
        buffer.ReadExactly(bytes, 0, length);
        return Encoding.UTF8.GetString(bytes);
    }

    private static string? Message(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            using var json = JsonDocument.Parse(body);
            if (json.RootElement.ValueKind == JsonValueKind.String)
            {
                return json.RootElement.GetString();
            }

            if (json.RootElement.ValueKind == JsonValueKind.Object)
            {
                foreach (var name in new[] { "detail", "title", "message" })
                {
                    if (json.RootElement.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
                        && !string.IsNullOrWhiteSpace(value.GetString()))
                    {
                        return value.GetString();
                    }
                }
            }
        }
        catch (JsonException)
        {
        }

        return body.Length > 200 ? body[..200] : body;
    }
}
