namespace Tasko.Application.Common.Interfaces;

public interface IPortalPasswordHasher
{
    string Hash(string password);

    bool Verify(string hash, string password);
}

public interface IStorefrontCustomerSession
{
    string Protect(int customerId, DateTimeOffset expiresAt);

    bool TryRead(string token, out int customerId);
}
