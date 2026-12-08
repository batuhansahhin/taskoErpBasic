using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Sales.Storefront.Commands.ManageB2CIntegration;

[Authorize(Roles = RoleSets.Channels)]
public record GetB2CIntegrationQuery : IRequest<B2CIntegrationDto>;

[Authorize(Roles = RoleSets.Channels)]
public record UpdateB2CIntegrationCommand : IRequest<B2CIntegrationDto>
{
    public bool IsStorefrontActive { get; init; } = true;

    public string? WebhookUrl { get; init; }

    public bool AutoSyncNewProducts { get; init; }

    public int SyncIntervalMinutes { get; init; } = 60;

    public bool RotateApiKey { get; init; }
}

[Authorize(Roles = RoleSets.Channels)]
public record GetB2CIntegrationLogsQuery : IRequest<IReadOnlyList<B2CIntegrationLogDto>>;

public class B2CIntegrationDto
{
    public bool IsStorefrontActive { get; init; }

    /// <summary>Düz anahtar yalnızca oluşturma/yenileme yanıtında bir kez döner; diğer yanıtlarda null.</summary>
    public string? ApiKey { get; init; }

    public string? ApiKeyMasked { get; init; }

    public bool HasApiKey { get; init; }

    public string? WebhookUrl { get; init; }

    public bool AutoSyncNewProducts { get; init; }

    public int SyncIntervalMinutes { get; init; }

    public DateTimeOffset UpdatedAt { get; init; }

    public int ListingCount { get; init; }

    public int PublishedCount { get; init; }

    public int CategorySettingCount { get; init; }
}

public class B2CIntegrationLogDto
{
    public int Id { get; init; }

    public string Source { get; init; } = string.Empty;

    public string Operation { get; init; } = string.Empty;

    public int AffectedRecords { get; init; }

    public bool IsSuccess { get; init; }

    public string? Detail { get; init; }

    public DateTimeOffset CreatedAt { get; init; }
}

public class UpdateB2CIntegrationCommandValidator : AbstractValidator<UpdateB2CIntegrationCommand>
{
    public UpdateB2CIntegrationCommandValidator()
    {
        RuleFor(command => command.SyncIntervalMinutes).InclusiveBetween(5, 1440);
        RuleFor(command => command.WebhookUrl).MaximumLength(500);
    }
}

public class GetB2CIntegrationQueryHandler : IRequestHandler<GetB2CIntegrationQuery, B2CIntegrationDto>
{
    private readonly IApplicationDbContext _context;

    public GetB2CIntegrationQueryHandler(IApplicationDbContext context) => _context = context;

    public async Task<B2CIntegrationDto> Handle(GetB2CIntegrationQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        await B2CIsolatedStore.EnsureSeededAsync(_context, companyId, cancellationToken);
        var config = await B2CIsolatedStore.GetOrCreateConfigAsync(_context, companyId, cancellationToken);
        return await MapAsync(_context, config, cancellationToken);
    }

    internal static async Task<B2CIntegrationDto> MapAsync(
        IApplicationDbContext context,
        Domain.Entities.B2CIntegrationConfig config,
        CancellationToken cancellationToken,
        string? newApiKey = null)
    {
        return new B2CIntegrationDto
        {
            IsStorefrontActive = config.IsStorefrontActive,
            ApiKey = newApiKey,
            ApiKeyMasked = B2CApiKeys.Mask(config.ApiKeyLast4),
            HasApiKey = config.ApiKeyHash is not null,
            WebhookUrl = config.WebhookUrl,
            AutoSyncNewProducts = config.AutoSyncNewProducts,
            SyncIntervalMinutes = config.SyncIntervalMinutes,
            UpdatedAt = config.UpdatedAt,
            ListingCount = await context.B2CProductListings.CountAsync(cancellationToken),
            PublishedCount = await context.B2CProductListings.CountAsync(item => item.IsPublished, cancellationToken),
            CategorySettingCount = await context.B2CCategorySettings.CountAsync(cancellationToken)
        };
    }
}

public class UpdateB2CIntegrationCommandHandler : IRequestHandler<UpdateB2CIntegrationCommand, B2CIntegrationDto>
{
    private readonly IApplicationDbContext _context;

    public UpdateB2CIntegrationCommandHandler(IApplicationDbContext context) => _context = context;

    public async Task<B2CIntegrationDto> Handle(UpdateB2CIntegrationCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var config = await B2CIsolatedStore.GetOrCreateConfigAsync(_context, companyId, cancellationToken);
        config.IsStorefrontActive = request.IsStorefrontActive;
        config.WebhookUrl = string.IsNullOrWhiteSpace(request.WebhookUrl) ? null : request.WebhookUrl.Trim();
        config.AutoSyncNewProducts = request.AutoSyncNewProducts;
        config.SyncIntervalMinutes = request.SyncIntervalMinutes;
        string? newApiKey = null;
        if (request.RotateApiKey || string.IsNullOrWhiteSpace(config.ApiKeyHash))
        {
            newApiKey = B2CApiKeys.Generate();
            config.ApiKeyHash = B2CApiKeys.Hash(newApiKey);
            config.ApiKeyLast4 = newApiKey[^4..];
        }

        config.UpdatedAt = DateTimeOffset.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        await B2CIsolatedStore.WriteLogAsync(
            _context, companyId, B2CIsolatedStore.SourcePanel, "UpdateIntegrationConfig", 1, true,
            $"StorefrontActive={config.IsStorefrontActive}; RotateKey={request.RotateApiKey}", cancellationToken);
        return await GetB2CIntegrationQueryHandler.MapAsync(_context, config, cancellationToken, newApiKey);
    }
}

public class GetB2CIntegrationLogsQueryHandler : IRequestHandler<GetB2CIntegrationLogsQuery, IReadOnlyList<B2CIntegrationLogDto>>
{
    private readonly IApplicationDbContext _context;

    public GetB2CIntegrationLogsQueryHandler(IApplicationDbContext context) => _context = context;

    public async Task<IReadOnlyList<B2CIntegrationLogDto>> Handle(GetB2CIntegrationLogsQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var rows = await _context.B2CIntegrationLogs.AsNoTracking()
            .Where(item => item.CompanyId == companyId)
            .OrderByDescending(item => item.Id)
            .Take(100)
            .ToListAsync(cancellationToken);
        return rows
            .OrderByDescending(item => item.CreatedAt)
            .Select(item => new B2CIntegrationLogDto
            {
                Id = item.Id,
                Source = item.Source,
                Operation = item.Operation,
                AffectedRecords = item.AffectedRecords,
                IsSuccess = item.IsSuccess,
                Detail = item.Detail,
                CreatedAt = item.CreatedAt
            })
            .ToList();
    }
}
