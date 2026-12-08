using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Sales.Marketplace;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.Marketplace.Queries.GetMarketplaceCredentials;

[Authorize(Roles = RoleSets.Channels)]
public record GetMarketplaceCredentialsQuery : IRequest<IReadOnlyList<MarketplaceCredentialDto>>;

public class MarketplaceCredentialDto
{
    public int Id { get; init; }

    public SalesChannel Channel { get; init; }

    public string StoreName { get; init; } = string.Empty;

    public string SupplierOrMerchantId { get; init; } = string.Empty;

    public string ApiKey { get; init; } = string.Empty;

    public string ApiSecret { get; init; } = string.Empty;

    public bool IsActive { get; init; }

    public bool IsSandbox { get; init; }

    public int SyncIntervalMinutes { get; init; }

    public DateTimeOffset? NextSyncAt { get; init; }

    public DateTimeOffset? LastOrderSyncAt { get; init; }

    public DateTimeOffset? LastStockSyncAt { get; init; }

    public string? LastSyncSummary { get; init; }

    public string? LastErrorMessage { get; init; }
}

public class GetMarketplaceCredentialsQueryHandler : IRequestHandler<GetMarketplaceCredentialsQuery, IReadOnlyList<MarketplaceCredentialDto>>
{
    private readonly IApplicationDbContext _context;

    private readonly ISecretProtector _secrets;

    public GetMarketplaceCredentialsQueryHandler(IApplicationDbContext context, ISecretProtector secrets)
    {
        _secrets = secrets;
        _context = context;
    }

    public async Task<IReadOnlyList<MarketplaceCredentialDto>> Handle(GetMarketplaceCredentialsQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var rows = await _context.MarketplaceCredentials
            .AsNoTracking()
            .Where(item => item.CompanyId == companyId)
            .OrderBy(item => item.Channel)
            .ThenBy(item => item.StoreName)
            .ToListAsync(cancellationToken);
        var summaries = await _context.IntegrationLogs
            .AsNoTracking()
            .Where(item => item.CompanyId == companyId && item.MarketplaceCredentialId != null)
            .OrderByDescending(item => item.Id)
            .Select(item => new { item.MarketplaceCredentialId, item.FriendlyMessage })
            .Take(500)
            .ToListAsync(cancellationToken);
        var latest = summaries
            .GroupBy(item => item.MarketplaceCredentialId!.Value)
            .ToDictionary(group => group.Key, group => group.First().FriendlyMessage);
        return rows.Select(item => new MarketplaceCredentialDto
        {
            Id = item.Id,
            Channel = item.Channel,
            StoreName = item.StoreName,
            SupplierOrMerchantId = item.SupplierOrMerchantId,
            ApiKey = MarketplaceSecrets.Mask(_secrets.Unprotect(item.ApiKey)),
            ApiSecret = MarketplaceSecrets.Mask(_secrets.Unprotect(item.ApiSecret)),
            IsActive = item.IsActive,
            IsSandbox = item.IsSandbox,
            SyncIntervalMinutes = item.SyncIntervalMinutes,
            NextSyncAt = item.NextSyncAt is DateTime next ? new DateTimeOffset(DateTime.SpecifyKind(next, DateTimeKind.Utc)) : null,
            LastOrderSyncAt = item.LastOrderSyncAt,
            LastStockSyncAt = item.LastStockSyncAt,
            LastSyncSummary = latest.GetValueOrDefault(item.Id),
            LastErrorMessage = item.LastErrorMessage
        }).ToList();
    }
}
