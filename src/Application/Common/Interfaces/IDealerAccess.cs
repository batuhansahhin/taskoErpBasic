namespace Tasko.Application.Common.Interfaces;

public interface IDealerPasswordHasher
{
    string Hash(string password);

    bool Verify(string hash, string password);
}

public interface IDealerSession
{
    string Protect(int customerId, DateTimeOffset expiresAt);

    bool TryRead(string token, out int customerId);
}

public interface IStorefrontCustomerSession
{
    string Protect(int customerId, DateTimeOffset expiresAt);

    bool TryRead(string token, out int customerId);
}
