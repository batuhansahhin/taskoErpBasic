using System.Collections.Concurrent;
using System.Reflection;
using System.Text;
using Tasko.Application.Auditing;

namespace Tasko.Application.Common.Logging;

/// <summary>
/// İstek nesnesini konsol logu için yazar. Adında Password, Token, Secret, Hash veya ApiKey geçen alanlar
/// <c>***</c> olarak maskelenir (ör. vitrin giriş ve kayıt komutlarındaki şifre); dosya içerikleri yalnız boyutuyla yazılır.
/// </summary>
public static class RequestFormatter
{
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> Properties = new();

    public static string Describe(object request)
    {
        var type = request.GetType();
        var properties = Properties.GetOrAdd(type, static t => t
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.CanRead && property.GetIndexParameters().Length == 0 && property.Name != "EqualityContract")
            .ToArray());

        var text = new StringBuilder(type.Name).Append(" { ");
        for (var index = 0; index < properties.Length; index++)
        {
            var property = properties[index];
            if (index > 0)
            {
                text.Append(", ");
            }

            text.Append(property.Name).Append(" = ");
            if (AuditCatalog.IsSensitive(property.Name))
            {
                text.Append("***");
                continue;
            }

            var value = property.GetValue(request);
            text.Append(value switch
            {
                byte[] bytes => $"byte[{bytes.Length}]",
                _ => value?.ToString()
            });
        }

        return text.Append(" }").ToString();
    }
}
