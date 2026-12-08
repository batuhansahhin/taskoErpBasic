using Tasko.Application.Common.Interfaces;
using Microsoft.AspNetCore.DataProtection;

namespace Tasko.Infrastructure.Identity;

public sealed class SecretProtector : ISecretProtector
{
    private readonly IDataProtector _protector;

    public SecretProtector(IDataProtectionProvider provider)
        => _protector = provider.CreateProtector("Tasko.Secrets.v1");

    public string Protect(string plaintext)
    {
        if (string.IsNullOrEmpty(plaintext) || ISecretProtector.IsProtected(plaintext))
        {
            return plaintext;
        }

        return ISecretProtector.Prefix + _protector.Protect(plaintext);
    }

    public string Unprotect(string stored)
    {
        if (!ISecretProtector.IsProtected(stored))
        {
            return stored;
        }

        return _protector.Unprotect(stored[ISecretProtector.Prefix.Length..]);
    }
}
