namespace Tasko.Application.Common.Interfaces;

/// <summary>
/// Bayi (B2B) ve vitrin (B2C) portal kimliği. Panel kimliğinden (<see cref="IUser"/>) izoledir;
/// istekteki Bearer token'dan bir kez çözülür. Endpoint'ler token ayrıştırmaz, request'ler müşteri id'si taşımaz.
/// </summary>
public interface IPortalUser
{
    /// <summary>Geçerli bayi token'ındaki müşteri id'si; token yoksa veya geçersizse null.</summary>
    int? DealerCustomerIdOrNull { get; }

    /// <summary>Geçerli vitrin müşteri token'ındaki id; token yoksa veya geçersizse null (misafir).</summary>
    int? StorefrontCustomerIdOrNull { get; }

    int DealerCustomerId => DealerCustomerIdOrNull ?? throw new UnauthorizedAccessException();

    int StorefrontCustomerId => StorefrontCustomerIdOrNull ?? throw new UnauthorizedAccessException();
}
