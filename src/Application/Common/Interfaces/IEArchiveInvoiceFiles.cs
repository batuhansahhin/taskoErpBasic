using Tasko.Domain.Enums;

namespace Tasko.Application.Common.Interfaces;

/// <summary>
/// Otomatik kesim için açılan e-arşiv sağlayıcıları. Yalnız gerçek test ortamında uçtan uca doğrulanmış sağlayıcı
/// açılır; listede olmayan sağlayıcıyla kesim yapılmaz ve anahtar kaydedilmez. <see cref="EArchiveProvider.Manual"/>
/// her zaman kullanılabilir, otomatik değildir.
/// </summary>
public interface IEArchiveProviderCatalog
{
    IReadOnlyList<EArchiveProvider> Automatic { get; }
}

/// <summary>Yüklenen fatura PDF'lerinin saklandığı yer (yerel disk; SaaS'ta nesne deposu).</summary>
public interface IInvoiceFileStore
{
    Task SaveAsync(int companyId, string token, Stream content, CancellationToken cancellationToken);

    /// <summary>Dosya yoksa null.</summary>
    Task<Stream?> OpenAsync(int companyId, string token, CancellationToken cancellationToken);

    Task DeleteAsync(int companyId, string token, CancellationToken cancellationToken);
}
