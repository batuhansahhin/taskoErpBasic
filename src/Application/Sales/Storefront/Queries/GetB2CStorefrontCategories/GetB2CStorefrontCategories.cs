using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Sales.Storefront.Queries.GetB2CStorefrontCategories;

[Authorize(Roles = RoleSets.Channels)]
public record GetB2CStorefrontCategoriesQuery : IRequest<IReadOnlyList<B2CStorefrontCategoryDto>>;

public class B2CStorefrontCategoryDto
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public bool IsVisibleOnB2C { get; init; }

    public int B2CMenuOrder { get; init; }

    public string? B2CDisplayName { get; init; }

    public string? CoverImageUrl { get; init; }

    public bool ShowAsCollectionBubble { get; init; }

    public string? CollectionBadge { get; init; }

    public int ProductCount { get; init; }
}

public class GetB2CStorefrontCategoriesQueryHandler : IRequestHandler<GetB2CStorefrontCategoriesQuery, IReadOnlyList<B2CStorefrontCategoryDto>>
{
    private readonly IApplicationDbContext _context;

    public GetB2CStorefrontCategoriesQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<B2CStorefrontCategoryDto>> Handle(GetB2CStorefrontCategoriesQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        await B2CIsolatedStore.EnsureSeededAsync(_context, companyId, cancellationToken);

        var categories = await _context.StockCategories.AsNoTracking()
            .Where(category => category.CompanyId == companyId)
            .ToListAsync(cancellationToken);
        var settings = await _context.B2CCategorySettings.AsNoTracking()
            .Where(setting => categories.Select(category => category.Id).Contains(setting.CategoryId))
            .ToListAsync(cancellationToken);
        var settingByCategory = settings.ToDictionary(setting => setting.CategoryId);
        var counts = await _context.StockCards.AsNoTracking()
            .Where(card => card.CompanyId == companyId && card.IsActive)
            .GroupBy(card => card.CategoryId)
            .Select(group => new { CategoryId = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);
        var countMap = counts.ToDictionary(item => item.CategoryId, item => item.Count);

        return categories
            .OrderBy(category => settingByCategory.TryGetValue(category.Id, out var setting) ? setting.MenuOrder : category.B2CMenuOrder)
            .ThenBy(category => category.Code)
            .Select(category =>
            {
                settingByCategory.TryGetValue(category.Id, out var setting);
                var badge = setting is { ShowAsCollectionBubble: true }
                    ? (string.IsNullOrWhiteSpace(setting.B2CDisplayName) ? "Koleksiyon" : setting.B2CDisplayName)
                    : null;
                return new B2CStorefrontCategoryDto
                {
                    Id = category.Id,
                    Code = category.Code,
                    Name = setting?.B2CDisplayName ?? category.Name,
                    IsVisibleOnB2C = setting?.IsVisibleOnB2C ?? category.IsVisibleOnB2C,
                    B2CMenuOrder = setting?.MenuOrder ?? category.B2CMenuOrder,
                    B2CDisplayName = setting?.B2CDisplayName,
                    CoverImageUrl = setting?.CoverImageUrl,
                    ShowAsCollectionBubble = setting?.ShowAsCollectionBubble ?? false,
                    CollectionBadge = badge,
                    ProductCount = countMap.GetValueOrDefault(category.Id)
                };
            }).ToList();
    }
}
