using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.Marketplace.Queries.GetIntegrationLogs;

[Authorize(Roles = RoleSets.Channels)]
public record GetIntegrationLogsQuery(SalesChannel? Channel, int? CredentialId, bool? Succeeded, DateOnly? Date, int? Take) : IRequest<IReadOnlyList<IntegrationLogDto>>;

public class IntegrationLogDto
{
    public int Id { get; init; }

    public int? MarketplaceCredentialId { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    public SalesChannel Channel { get; init; }

    public string StoreName { get; init; } = string.Empty;

    public MarketplaceOperationType OperationType { get; init; }

    public bool IsSuccess { get; init; }

    public string FriendlyMessage { get; init; } = string.Empty;

    public string? TechnicalDetail { get; init; }
}

public class GetIntegrationLogsQueryHandler : IRequestHandler<GetIntegrationLogsQuery, IReadOnlyList<IntegrationLogDto>>
{
    private readonly IApplicationDbContext _context;

    public GetIntegrationLogsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<IntegrationLogDto>> Handle(GetIntegrationLogsQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var query = _context.IntegrationLogs.AsNoTracking().Where(item => item.CompanyId == companyId);
        if (request.Channel is SalesChannel channel)
        {
            query = query.Where(item => item.Channel == channel);
        }

        if (request.CredentialId is int credentialId)
        {
            query = query.Where(item => item.MarketplaceCredentialId == credentialId);
        }

        if (request.Succeeded is bool succeeded)
        {
            query = query.Where(item => item.IsSuccess == succeeded);
        }

        var projected = query
            .OrderByDescending(item => item.Id)
            .Select(item => new IntegrationLogDto
            {
                Id = item.Id,
                MarketplaceCredentialId = item.MarketplaceCredentialId,
                CreatedAt = item.CreatedAt,
                Channel = item.Channel,
                StoreName = item.StoreName,
                OperationType = item.OperationType,
                IsSuccess = item.IsSuccess,
                FriendlyMessage = item.FriendlyMessage,
                TechnicalDetail = item.TechnicalDetail
            });

        var take = request.Take is > 0 and <= 200 ? request.Take.Value : 200;
        if (request.Date is not DateOnly date)
        {
            return await projected.Take(take).ToListAsync(cancellationToken);
        }

        // SQLite cannot translate DateTimeOffset comparisons. The day is Turkey local time,
        // matching the tr-TR timestamps shown in the log list.
        var start = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(3));
        var end = start.AddDays(1);
        var recent = await projected.Take(1000).ToListAsync(cancellationToken);
        return recent.Where(item => item.CreatedAt >= start && item.CreatedAt < end).Take(take).ToList();
    }
}
