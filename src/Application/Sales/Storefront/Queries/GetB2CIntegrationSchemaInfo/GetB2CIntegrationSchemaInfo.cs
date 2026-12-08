using Tasko.Application.Common.Interfaces;

namespace Tasko.Application.Sales.Storefront.Queries.GetB2CIntegrationSchemaInfo;

public record GetB2CIntegrationSchemaInfoQuery : IRequest<B2CIntegrationSchemaInfoDto>;

public class B2CIntegrationSchemaInfoDto
{
    public IReadOnlyList<B2CTableSchemaDto> Tables { get; init; } = [];

    public B2CIntegrationStatsDto Stats { get; init; } = new();

    public IReadOnlyList<string> SampleSql { get; init; } = [];

    public IReadOnlyList<string> SampleApi { get; init; } = [];
}

public class B2CTableSchemaDto
{
    public string TableName { get; init; } = string.Empty;

    public IReadOnlyList<string> Columns { get; init; } = [];
}

public class B2CIntegrationStatsDto
{
    public int ListingCount { get; init; }

    public int PublishedCount { get; init; }

    public int CategorySettingCount { get; init; }

    public int LogCount { get; init; }

    public bool IsStorefrontActive { get; init; }
}

public class GetB2CIntegrationSchemaInfoQueryHandler : IRequestHandler<GetB2CIntegrationSchemaInfoQuery, B2CIntegrationSchemaInfoDto>
{
    private readonly IApplicationDbContext _context;

    public GetB2CIntegrationSchemaInfoQueryHandler(IApplicationDbContext context) => _context = context;

    public async Task<B2CIntegrationSchemaInfoDto> Handle(GetB2CIntegrationSchemaInfoQuery request, CancellationToken cancellationToken)
    {
        var companyId = await _context.Companies.Select(company => company.Id).FirstAsync(cancellationToken);
        await B2CIsolatedStore.EnsureSeededAsync(_context, companyId, cancellationToken);
        var config = await B2CIsolatedStore.GetOrCreateConfigAsync(_context, companyId, cancellationToken);

        return new B2CIntegrationSchemaInfoDto
        {
            Tables =
            [
                new B2CTableSchemaDto
                {
                    TableName = "B2CProductListings",
                    Columns =
                    [
                        "Id", "ProductId", "ExternalSku", "IsPublished", "B2CPrice", "CompareAtPrice",
                        "IsFeatured", "DisplayOrder", "CustomTitle", "SyncSource", "LastSyncedAt"
                    ]
                },
                new B2CTableSchemaDto
                {
                    TableName = "B2CCategorySettings",
                    Columns =
                    [
                        "Id", "CategoryId", "IsVisibleOnB2C", "B2CDisplayName", "MenuOrder",
                        "CoverImageUrl", "ShowAsCollectionBubble"
                    ]
                },
                new B2CTableSchemaDto
                {
                    TableName = "B2CIntegrationConfigs",
                    Columns =
                    [
                        "Id", "CompanyId", "IsStorefrontActive", "ApiKeyHash", "ApiKeyLast4", "WebhookUrl",
                        "AutoSyncNewProducts", "SyncIntervalMinutes", "UpdatedAt"
                    ]
                },
                new B2CTableSchemaDto
                {
                    TableName = "B2CIntegrationLogs",
                    Columns = ["Id", "CompanyId", "Source", "Operation", "AffectedRecords", "IsSuccess", "Detail", "CreatedAt"]
                }
            ],
            Stats = new B2CIntegrationStatsDto
            {
                ListingCount = await _context.B2CProductListings.CountAsync(cancellationToken),
                PublishedCount = await _context.B2CProductListings.CountAsync(item => item.IsPublished, cancellationToken),
                CategorySettingCount = await _context.B2CCategorySettings.CountAsync(cancellationToken),
                LogCount = await _context.B2CIntegrationLogs.CountAsync(item => item.CompanyId == companyId, cancellationToken),
                IsStorefrontActive = config.IsStorefrontActive
            },
            SampleSql =
            [
                "SELECT ProductId, ExternalSku, IsPublished, B2CPrice, DisplayOrder FROM B2CProductListings WHERE IsPublished = 1 ORDER BY DisplayOrder;",
                "UPDATE B2CProductListings SET B2CPrice = 149.90, IsPublished = 1, SyncSource = 'ExternalSql', LastSyncedAt = SYSUTCDATETIME() WHERE ExternalSku = '8690000001101';",
                "UPDATE B2CCategorySettings SET IsVisibleOnB2C = 1, MenuOrder = 10, ShowAsCollectionBubble = 1 WHERE CategoryId = 2;"
            ],
            SampleApi =
            [
                "POST /api/b2c-integration/sync-products",
                "Header: X-B2C-Api-Key: <api-key>",
                "Body: { \"items\": [ { \"sku\": \"KUP-0001\", \"b2CPrice\": 149.9, \"isPublished\": true, \"displayOrder\": 10 } ] }",
                "GET /api/b2c-integration/schema-info"
            ]
        };
    }
}
