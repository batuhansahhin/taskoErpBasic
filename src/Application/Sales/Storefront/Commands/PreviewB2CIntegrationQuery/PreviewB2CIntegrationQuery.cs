using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Sales.Storefront.Commands.PreviewB2CIntegrationQuery;

/// <summary>
/// Salt-okunur, yapılandırılmış B2C tablo önizlemesi. Serbest SQL kabul edilmez:
/// tablo yalnızca izinli anahtarlardan biridir, kolonlar sabittir ve sorgu şirkete göre sınırlanır.
/// </summary>
[Authorize(Roles = RoleSets.Channels)]
public record PreviewB2CIntegrationQueryCommand(string Table, string? Search = null) : IRequest<B2CIntegrationQueryPreviewDto>;

public class B2CIntegrationQueryPreviewDto
{
    public IReadOnlyList<string> Columns { get; init; } = [];

    public IReadOnlyList<IReadOnlyList<object?>> Rows { get; init; } = [];

    public int RowCount { get; init; }
}

public static class B2CPreviewTables
{
    public const string Listings = "listings";
    public const string Categories = "categories";
    public const string Config = "config";
    public const string Logs = "logs";

    public static readonly IReadOnlyList<string> All = [Listings, Categories, Config, Logs];
}

public class PreviewB2CIntegrationQueryCommandValidator : AbstractValidator<PreviewB2CIntegrationQueryCommand>
{
    public PreviewB2CIntegrationQueryCommandValidator()
    {
        RuleFor(command => command.Table)
            .Must(table => B2CPreviewTables.All.Contains(table))
            .WithMessage("Tablo izni yok. İzinli: " + string.Join(", ", B2CPreviewTables.All) + ".");
        RuleFor(command => command.Search).MaximumLength(100);
    }
}

public class PreviewB2CIntegrationQueryCommandHandler
    : IRequestHandler<PreviewB2CIntegrationQueryCommand, B2CIntegrationQueryPreviewDto>
{
    private const int MaxRows = 100;

    private readonly IApplicationDbContext _context;

    public PreviewB2CIntegrationQueryCommandHandler(IApplicationDbContext context) => _context = context;

    public async Task<B2CIntegrationQueryPreviewDto> Handle(
        PreviewB2CIntegrationQueryCommand request,
        CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var search = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim();

        var result = request.Table switch
        {
            B2CPreviewTables.Listings => await ListingsAsync(companyId, search, cancellationToken),
            B2CPreviewTables.Categories => await CategoriesAsync(companyId, search, cancellationToken),
            B2CPreviewTables.Config => await ConfigAsync(companyId, cancellationToken),
            _ => await LogsAsync(companyId, search, cancellationToken),
        };

        await B2CIsolatedStore.WriteLogAsync(
            _context, companyId, B2CIsolatedStore.SourcePanel, "QueryPreview", result.RowCount, true,
            $"table={request.Table}", cancellationToken);
        return result;
    }

    private async Task<B2CIntegrationQueryPreviewDto> ListingsAsync(int companyId, string? search, CancellationToken cancellationToken)
    {
        var query = _context.B2CProductListings.AsNoTracking().Where(item => item.Product.CompanyId == companyId);
        if (search is not null)
        {
            query = query.Where(item => item.Product.Code.Contains(search)
                || item.Product.Name.Contains(search)
                || (item.ExternalSku != null && item.ExternalSku.Contains(search)));
        }

        var rows = await query
            .OrderBy(item => item.DisplayOrder).ThenBy(item => item.ProductId)
            .Take(MaxRows)
            .Select(item => new object?[]
            {
                item.ProductId, item.Product.Code, item.Product.Name, item.ExternalSku, item.IsPublished,
                item.B2CPrice, item.DisplayOrder, item.SyncSource,
            })
            .ToListAsync(cancellationToken);

        return Build(["ProductId", "Code", "Name", "ExternalSku", "IsPublished", "B2CPrice", "DisplayOrder", "SyncSource"], rows);
    }

    private async Task<B2CIntegrationQueryPreviewDto> CategoriesAsync(int companyId, string? search, CancellationToken cancellationToken)
    {
        var query = _context.B2CCategorySettings.AsNoTracking().Where(item => item.Category.CompanyId == companyId);
        if (search is not null)
        {
            query = query.Where(item => item.Category.Name.Contains(search)
                || (item.B2CDisplayName != null && item.B2CDisplayName.Contains(search)));
        }

        var rows = await query
            .OrderBy(item => item.MenuOrder).ThenBy(item => item.CategoryId)
            .Take(MaxRows)
            .Select(item => new object?[]
            {
                item.CategoryId, item.Category.Name, item.IsVisibleOnB2C, item.B2CDisplayName, item.MenuOrder,
                item.ShowAsCollectionBubble,
            })
            .ToListAsync(cancellationToken);

        return Build(["CategoryId", "Category", "IsVisibleOnB2C", "B2CDisplayName", "MenuOrder", "ShowAsCollectionBubble"], rows);
    }

    private async Task<B2CIntegrationQueryPreviewDto> ConfigAsync(int companyId, CancellationToken cancellationToken)
    {
        // API anahtarı bilinçli olarak önizlemeye dahil edilmez.
        var rows = await _context.B2CIntegrationConfigs.AsNoTracking()
            .Where(item => item.CompanyId == companyId)
            .Take(MaxRows)
            .Select(item => new object?[]
            {
                item.IsStorefrontActive, item.UnpublishWhenOutOfStock, item.HideUncategorizedProducts,
                item.AutoSyncNewProducts, item.UseStorePriceWhenB2CPriceZero, item.SafetyStockBuffer, item.SyncIntervalMinutes,
            })
            .ToListAsync(cancellationToken);

        return Build(
            ["IsStorefrontActive", "UnpublishWhenOutOfStock", "HideUncategorizedProducts", "AutoSyncNewProducts",
                "UseStorePriceWhenB2CPriceZero", "SafetyStockBuffer", "SyncIntervalMinutes"],
            rows);
    }

    private async Task<B2CIntegrationQueryPreviewDto> LogsAsync(int companyId, string? search, CancellationToken cancellationToken)
    {
        var query = _context.B2CIntegrationLogs.AsNoTracking().Where(item => item.CompanyId == companyId);
        if (search is not null)
        {
            query = query.Where(item => item.Operation.Contains(search) || item.Source.Contains(search));
        }

        var rows = await query
            .OrderByDescending(item => item.Id)
            .Take(MaxRows)
            .Select(item => new object?[]
            {
                item.Id, item.Source, item.Operation, item.AffectedRecords, item.IsSuccess, item.CreatedAt,
            })
            .ToListAsync(cancellationToken);

        return Build(["Id", "Source", "Operation", "AffectedRecords", "IsSuccess", "CreatedAt"], rows);
    }

    private static B2CIntegrationQueryPreviewDto Build(IReadOnlyList<string> columns, List<object?[]> rows) => new()
    {
        Columns = columns,
        Rows = rows,
        RowCount = rows.Count,
    };
}
