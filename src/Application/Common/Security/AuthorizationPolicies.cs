using System.Reflection;

namespace Tasko.Application.Common.Security;

/// <summary>
/// Endpoint politikaları. Her <see cref="RoleSets"/> sabiti aynı adla bir rol politikasıdır
/// (örn. <c>RequireAuthorization(nameof(RoleSets.InventoryRead))</c>).
/// </summary>
public static class AuthorizationPolicies
{
    /// <summary>Yalnızca oturum gerektiren uçlar (çıkış, kendi profilim).</summary>
    public const string Authenticated = nameof(Authenticated);

    public static IEnumerable<(string Name, string[] Roles)> RoleSetPolicies() =>
        typeof(RoleSets)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (field.Name, ((string)field.GetRawConstantValue()!).Split(',')));
}
