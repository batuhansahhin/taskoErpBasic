namespace Tasko.Application.Common.Interfaces;

/// <summary>
/// Entegrasyon sırlarını (pazaryeri, e-arşiv API anahtarları) veritabanında şifreli tutar.
/// Şifreli değerler <see cref="Prefix"/> ile başlar; önek taşımayan eski düz metin değerler
/// <see cref="Unprotect"/> tarafından olduğu gibi döner ve başlangıçta bir kez şifrelenir.
/// </summary>
public interface ISecretProtector
{
    const string Prefix = "enc:v1:";

    string Protect(string plaintext);

    string Unprotect(string stored);

    static bool IsProtected(string? stored) => stored is not null && stored.StartsWith(Prefix, StringComparison.Ordinal);
}
