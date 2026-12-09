namespace Tasko.Application.Common.Interfaces;

/// <summary>
/// Vitrin (B2C) müşteri portal kimliği. Panel kimliğinden (<see cref="IUser"/>) izoledir;
/// istekteki Bearer token'dan bir kez çözülür. Endpoint'ler token ayrıştırmaz, request'ler müşteri id'si taşımaz.
/// </summary>
public interface IPortalUser
{
    /// <summary>Geçerli vitrin müşteri token'ındaki id; token yoksa veya geçersizse null (misafir).</summary>
    int? StorefrontCustomerIdOrNull { get; }

    int StorefrontCustomerId => StorefrontCustomerIdOrNull ?? throw new UnauthorizedAccessException();
}
