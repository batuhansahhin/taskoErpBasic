using System.Security.Cryptography;
using System.Text;

namespace Tasko.Application.Sales.Storefront;

/// <summary>
/// B2C dış entegrasyon API anahtarı: düz anahtar yalnızca üretildiği an döner,
/// veritabanında SHA-256 özeti ve son 4 karakteri tutulur.
/// </summary>
public static class B2CApiKeys
{
    public static string Generate() => Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();

    public static string Hash(string apiKey) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(apiKey)));

    public static bool Matches(string? storedHash, string presentedKey)
    {
        if (string.IsNullOrEmpty(storedHash) || string.IsNullOrEmpty(presentedKey))
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(storedHash.ToUpperInvariant()),
            Encoding.ASCII.GetBytes(Hash(presentedKey)));
    }

    public static string? Mask(string? last4) => last4 is null ? null : "••••••••" + last4;
}
