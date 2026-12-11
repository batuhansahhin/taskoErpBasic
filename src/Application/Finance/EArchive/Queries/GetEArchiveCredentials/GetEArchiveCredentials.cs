using Tasko.Application.Sales.Marketplace;
using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;

namespace Tasko.Application.Finance.EArchive.Queries.GetEArchiveCredentials;

[Authorize(Roles = RoleSets.Finance)]
public record GetEArchiveCredentialsQuery : IRequest<IReadOnlyList<EArchiveCredentialDto>>;

public class EArchiveCredentialDto
{
    public EArchiveProvider Provider { get; init; }

    public string BaseUrl { get; init; } = string.Empty;

    public string ApiKey { get; init; } = string.Empty;

    public string ApiSecret { get; init; } = string.Empty;

    public string CompanyOrSupplierId { get; init; } = string.Empty;

    public bool HasApiKey { get; init; }
}

public class GetEArchiveCredentialsQueryHandler : IRequestHandler<GetEArchiveCredentialsQuery, IReadOnlyList<EArchiveCredentialDto>>
{
    private readonly IApplicationDbContext _context;

    private readonly ISecretProtector _secrets;

    private readonly IEArchiveProviderCatalog _catalog;

    public GetEArchiveCredentialsQueryHandler(IApplicationDbContext context, ISecretProtector secrets, IEArchiveProviderCatalog catalog)
    {
        _catalog = catalog;
        _secrets = secrets;
        _context = context;
    }

    public async Task<IReadOnlyList<EArchiveCredentialDto>> Handle(GetEArchiveCredentialsQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var rows = await _context.EArchiveCredentials.AsNoTracking()
            .Where(item => item.CompanyId == companyId)
            .ToListAsync(cancellationToken);

        // Yalnız otomatik kesime açılmış (doğrulanmış) sağlayıcılar listelenir; boş liste = manuel fatura modu.
        return _catalog.Automatic
            .Select(provider =>
            {
                var row = rows.SingleOrDefault(item => item.Provider == provider);
                return new EArchiveCredentialDto
                {
                    Provider = provider,
                    BaseUrl = row?.BaseUrl ?? string.Empty,
                    ApiKey = MarketplaceSecrets.Mask(_secrets.Unprotect(row?.ApiKey ?? string.Empty)),
                    ApiSecret = MarketplaceSecrets.Mask(_secrets.Unprotect(row?.ApiSecret ?? string.Empty)),
                    CompanyOrSupplierId = row?.CompanyOrSupplierId ?? string.Empty,
                    HasApiKey = !string.IsNullOrWhiteSpace(row?.ApiKey)
                };
            })
            .ToList();
    }
}
