using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;
using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Enums;

namespace Tasko.Infrastructure.EArchive;

public class EArchiveProviderCatalog : IEArchiveProviderCatalog
{
    public EArchiveProviderCatalog(IOptions<EArchiveOptions> options)
    {
        Automatic = options.Value.EnabledProviders
            .Where(provider => provider != EArchiveProvider.Manual)
            .Distinct()
            .ToList();
    }

    public IReadOnlyList<EArchiveProvider> Automatic { get; }
}

/// <summary>
/// PDF'ler web kökünün dışında, <c>App_Data/earchive/{firma}/{anahtar}.pdf</c> altında durur; yalnız anahtarlı uçtan
/// okunur.
/// </summary>
public class LocalInvoiceFileStore : IInvoiceFileStore
{
    private readonly string _root;

    public LocalInvoiceFileStore(IWebHostEnvironment environment)
    {
        _root = Path.Combine(environment.ContentRootPath, "App_Data", "earchive");
    }

    public async Task SaveAsync(int companyId, string token, Stream content, CancellationToken cancellationToken)
    {
        var path = PathFor(companyId, token);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var target = File.Create(path);
        await content.CopyToAsync(target, cancellationToken);
    }

    public Task<Stream?> OpenAsync(int companyId, string token, CancellationToken cancellationToken)
    {
        var path = PathFor(companyId, token);
        return Task.FromResult<Stream?>(File.Exists(path) ? File.OpenRead(path) : null);
    }

    public Task DeleteAsync(int companyId, string token, CancellationToken cancellationToken)
    {
        var path = PathFor(companyId, token);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    private string PathFor(int companyId, string token)
    {
        // Anahtar yalnız hex karakterdir; yol dışına çıkamaz.
        if (token.Length == 0 || !token.All(char.IsAsciiHexDigit))
        {
            throw new ArgumentException("Geçersiz dosya anahtarı.", nameof(token));
        }

        return Path.Combine(_root, companyId.ToString(System.Globalization.CultureInfo.InvariantCulture), token + ".pdf");
    }
}
