using Tasko.Application.Common.Interfaces;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;

namespace Tasko.Infrastructure.Identity;

public class DealerPasswordHasher : IDealerPasswordHasher
{
    private readonly PasswordHasher<DealerPasswordHasher> _hasher = new();

    public string Hash(string password) => _hasher.HashPassword(this, password);

    public bool Verify(string hash, string password)
        => _hasher.VerifyHashedPassword(this, hash, password) != PasswordVerificationResult.Failed;
}

public class DealerSession : IDealerSession
{
    private readonly IDataProtector _protector;

    public DealerSession(IDataProtectionProvider provider)
    {
        _protector = provider.CreateProtector("Tasko.B2B.DealerSession");
    }

    public string Protect(int customerId, DateTimeOffset expiresAt)
        => _protector.Protect($"{customerId}|{expiresAt.UtcTicks}");

    public bool TryRead(string token, out int customerId)
        => StorefrontSessionReader.TryRead(_protector, token, out customerId);
}

public class StorefrontCustomerSession : IStorefrontCustomerSession
{
    private readonly IDataProtector _protector;

    public StorefrontCustomerSession(IDataProtectionProvider provider)
    {
        _protector = provider.CreateProtector("Tasko.B2C.CustomerSession");
    }

    public string Protect(int customerId, DateTimeOffset expiresAt)
        => _protector.Protect($"{customerId}|{expiresAt.UtcTicks}");

    public bool TryRead(string token, out int customerId)
        => StorefrontSessionReader.TryRead(_protector, token, out customerId);
}

internal static class StorefrontSessionReader
{
    public static bool TryRead(IDataProtector protector, string token, out int customerId)
    {
        customerId = 0;
        try
        {
            var parts = protector.Unprotect(token).Split('|');
            if (parts.Length != 2 || !int.TryParse(parts[0], out customerId) || !long.TryParse(parts[1], out var ticks))
            {
                return false;
            }

            return new DateTimeOffset(ticks, TimeSpan.Zero) > DateTimeOffset.UtcNow;
        }
        catch (Exception)
        {
            customerId = 0;
            return false;
        }
    }
}
