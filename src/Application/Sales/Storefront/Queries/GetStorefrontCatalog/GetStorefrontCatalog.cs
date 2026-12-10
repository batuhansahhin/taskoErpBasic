using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Sales.Campaigns;
using Tasko.Application.Sales.Storefront;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.Storefront.Queries.GetStorefrontCatalog;

public record GetStorefrontCategoriesQuery : IRequest<IReadOnlyList<StorefrontCategoryDto>>;

public record GetStorefrontProductsQuery : IRequest<IReadOnlyList<StorefrontProductDto>>;

public record GetStorefrontProductQuery(string Slug) : IRequest<StorefrontProductDetailDto>;

public class StorefrontCategoryDto
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string? CollectionBadge { get; init; }

    /// <summary>Üst kategori (ağaç); üst kategori vitrinde yoksa boş.</summary>
    public int? ParentId { get; init; }
}

public class StorefrontProductDto
{
    public int Id { get; init; }

    public string Slug { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string Code { get; init; } = string.Empty;

    public int CategoryId { get; init; }

    public string CategoryName { get; init; } = string.Empty;

    /// <summary>Stok kartındaki barkod.</summary>
    public string? Barcode { get; init; }

    public decimal SalePrice { get; init; }

    public decimal? CompareAtPrice { get; init; }

    public decimal Quantity { get; init; }

    public bool IsFeatured { get; init; }

    public bool IsBundle { get; init; }

    public int DisplayOrder { get; init; }

    public DateTimeOffset Created { get; init; }

    public string? CoverImageUrl { get; init; }

    public string? HoverImageUrl { get; init; }

    public string? CampaignName { get; init; }
}

public class StorefrontVariantDto
{
    public int Id { get; init; }

    public string Slug { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string Color { get; init; } = string.Empty;

    public string Size { get; init; } = string.Empty;

    public decimal SalePrice { get; init; }

    public decimal? CompareAtPrice { get; init; }

    public decimal Quantity { get; init; }
}

public class StorefrontImageDto
{
    public string ImageUrl { get; init; } = string.Empty;

    public int DisplayOrder { get; init; }

    public bool IsCover { get; init; }
}

public class StorefrontProductDetailDto : StorefrontProductDto
{
    public string WebDescription { get; init; } = string.Empty;

    public decimal FreeShippingThreshold { get; init; }

    public IReadOnlyList<StorefrontImageDto> Images { get; init; } = [];

    public IReadOnlyList<StorefrontVariantDto> Variants { get; init; } = [];

    public IReadOnlyList<StorefrontProductDto> SimilarProducts { get; init; } = [];
}

public class GetStorefrontCategoriesQueryHandler : IRequestHandler<GetStorefrontCategoriesQuery, IReadOnlyList<StorefrontCategoryDto>>
{
    private readonly IApplicationDbContext _context;

    public GetStorefrontCategoriesQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<StorefrontCategoryDto>> Handle(GetStorefrontCategoriesQuery request, CancellationToken cancellationToken)
    {
        var visible = await StorefrontStock.VisibleAsync(_context, cancellationToken);
        // Ürünü olan kategoriler ve ağaç bütün kalsın diye onların üst kategorileri.
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var all = await _context.StockCategories.AsNoTracking()
            .Where(category => category.CompanyId == companyId)
            .ToDictionaryAsync(category => category.Id, cancellationToken);
        var withAncestors = new HashSet<int>();
        foreach (var id in visible.Select(item => item.CategoryId).Distinct())
        {
            int? current = id;
            while (current is int currentId && all.TryGetValue(currentId, out var category) && withAncestors.Add(currentId))
            {
                current = category.ParentId;
            }
        }

        var categoryIds = withAncestors.ToList();
        var categories = categoryIds.Select(id => all[id]).ToList();
        var settings = await _context.B2CCategorySettings.AsNoTracking()
            .Where(setting => categoryIds.Contains(setting.CategoryId))
            .ToListAsync(cancellationToken);
        var settingById = settings.ToDictionary(setting => setting.CategoryId);
        var shown = categories
            .Where(category => settingById.TryGetValue(category.Id, out var setting) ? setting.IsVisibleOnB2C : category.IsVisibleOnB2C)
            .ToList();
        var shownIds = shown.Select(category => category.Id).ToHashSet();
        return shown
            .OrderBy(category => settingById.TryGetValue(category.Id, out var setting) ? setting.MenuOrder : category.B2CMenuOrder)
            .ThenBy(category => category.Code)
            .Select(category =>
            {
                settingById.TryGetValue(category.Id, out var setting);
                return new StorefrontCategoryDto
                {
                    Id = category.Id,
                    Code = category.Code,
                    Name = string.IsNullOrWhiteSpace(setting?.B2CDisplayName) ? category.Name : setting!.B2CDisplayName!,
                    CollectionBadge = setting is { ShowAsCollectionBubble: true }
                        ? (string.IsNullOrWhiteSpace(setting.B2CDisplayName) ? "Koleksiyon" : setting.B2CDisplayName)
                        : category.CollectionBadge,
                    ParentId = category.ParentId is int parentId && shownIds.Contains(parentId) ? parentId : (int?)null
                };
            })
            .ToList();
    }
}

public class GetStorefrontProductsQueryHandler : IRequestHandler<GetStorefrontProductsQuery, IReadOnlyList<StorefrontProductDto>>
{
    private readonly IApplicationDbContext _context;

    public GetStorefrontProductsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<StorefrontProductDto>> Handle(GetStorefrontProductsQuery request, CancellationToken cancellationToken)
    {
        return await StorefrontStock.VisibleAsync(_context, cancellationToken);
    }
}

public class GetStorefrontProductQueryHandler : IRequestHandler<GetStorefrontProductQuery, StorefrontProductDetailDto>
{
    private readonly IApplicationDbContext _context;

    public GetStorefrontProductQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<StorefrontProductDetailDto> Handle(GetStorefrontProductQuery request, CancellationToken cancellationToken)
    {
        var slug = request.Slug.Trim();
        var publishedIds = await _context.B2CProductListings.AsNoTracking()
            .Where(listing => listing.IsPublished)
            .Select(listing => listing.ProductId)
            .ToListAsync(cancellationToken);
        var card = await _context.StockCards.AsNoTracking()
            .Include(item => item.Category)
            .SingleOrDefaultAsync(
                item => item.IsActive && publishedIds.Contains(item.Id) && item.Slug == slug,
                cancellationToken);
        Guard.Against.NotFound(slug, card);

        var variantsQuery = card.ParentProductId is int parentId
            ? _context.StockCards.AsNoTracking().Where(item => item.ParentProductId == parentId && item.Id != card.Id)
            : _context.StockCards.AsNoTracking().Where(item => item.ParentProductId == card.Id);
        var variants = await variantsQuery
            .Include(item => item.Category)
            .Where(item => item.IsActive && publishedIds.Contains(item.Id) && item.Slug != null)
            .OrderBy(item => item.Code)
            .ToListAsync(cancellationToken);

        var family = variants.Append(card).ToList();
        var snapshot = await StorefrontStock.LoadAsync(_context, family, cancellationToken);
        var images = await _context.ProductImages.AsNoTracking()
            .Where(image => image.ProductId == card.Id)
            .OrderByDescending(image => image.IsCover)
            .ThenBy(image => image.DisplayOrder)
            .Select(image => new StorefrontImageDto
            {
                ImageUrl = image.ImageUrl,
                DisplayOrder = image.DisplayOrder,
                IsCover = image.IsCover
            })
            .ToListAsync(cancellationToken);
        var item = StorefrontStock.ToListItem(card, snapshot);
        var excludeIds = family.Select(row => row.Id).ToHashSet();
        var similarCards = await _context.StockCards.AsNoTracking()
            .Include(row => row.Category)
            .Where(row => row.CompanyId == card.CompanyId
                && row.IsActive
                && publishedIds.Contains(row.Id)
                && row.Slug != null
                && row.CategoryId == card.CategoryId
                && !excludeIds.Contains(row.Id)
                && row.ParentProductId == null)
            .Take(12)
            .ToListAsync(cancellationToken);
        var similarSnapshot = similarCards.Count == 0
            ? snapshot
            : await StorefrontStock.LoadAsync(_context, similarCards, cancellationToken);
        similarCards = similarCards
            .OrderByDescending(row => similarSnapshot.Listings.TryGetValue(row.Id, out var listing) && listing.IsFeatured)
            .ThenBy(row => similarSnapshot.Listings.TryGetValue(row.Id, out var listing) ? listing.DisplayOrder : row.B2CDisplayOrder)
            .ThenBy(row => row.Code)
            .Take(4)
            .ToList();
        var freeShipping = snapshot.FreeShippingThreshold;

        return new StorefrontProductDetailDto
        {
            Id = item.Id,
            Slug = item.Slug,
            Name = item.Name,
            Code = item.Code,
            CategoryId = item.CategoryId,
            CategoryName = item.CategoryName,
            SalePrice = item.SalePrice,
            CompareAtPrice = item.CompareAtPrice,
            Quantity = item.Quantity,
            IsFeatured = item.IsFeatured,
            IsBundle = item.IsBundle,
            DisplayOrder = item.DisplayOrder,
            Created = item.Created,
            CoverImageUrl = item.CoverImageUrl,
            HoverImageUrl = item.HoverImageUrl,
            CampaignName = item.CampaignName,
            WebDescription = card.WebDescription ?? string.Empty,
            FreeShippingThreshold = freeShipping,
            Images = images,
            Variants = variants.Select(variant =>
            {
                var row = StorefrontStock.ToListItem(variant, snapshot);
                return new StorefrontVariantDto
                {
                    Id = row.Id,
                    Slug = row.Slug,
                    Name = row.Name,
                    Color = variant.Color ?? string.Empty,
                    Size = variant.Size ?? string.Empty,
                    SalePrice = row.SalePrice,
                    CompareAtPrice = row.CompareAtPrice,
                    Quantity = row.Quantity
                };
            }).ToList(),
            SimilarProducts = similarCards
                .Select(row => StorefrontStock.ToListItem(row, similarSnapshot))
                .Where(row => row.Quantity > 0 || !similarSnapshot.HideOutOfStockProducts)
                .Take(4)
                .ToList()
        };
    }
}

internal sealed class StorefrontStockSnapshot
{
    public int? WarehouseId { get; init; }

    public List<StockBalance> Balances { get; init; } = [];

    public List<ProductBundleItem> Recipe { get; init; } = [];

    public Dictionary<int, B2CProductListing> Listings { get; init; } = [];

    public List<ProductImage> Covers { get; init; } = [];

    public List<Campaign> Campaigns { get; init; } = [];

    public Dictionary<int, decimal> OnHandByCard { get; init; } = [];

    public DateTimeOffset UtcNow { get; init; }

    public bool HideUncategorizedProducts { get; init; } = true;

    public bool HideOutOfStockProducts { get; init; } = true;

    public bool IsStorefrontActive { get; init; } = true;

    public bool UseStorePriceWhenB2CPriceZero { get; init; } = true;

    public int SafetyStockBuffer { get; init; }

    public decimal FreeShippingThreshold { get; init; }
}

internal static class StorefrontStock
{
    public static async Task<StorefrontStockSnapshot> LoadAsync(
        IApplicationDbContext context,
        IReadOnlyList<StockCard> cards,
        CancellationToken cancellationToken)
    {
        var companyId = cards.FirstOrDefault()?.CompanyId
            ?? await context.Companies.AsNoTracking().Select(company => company.Id).FirstAsync(cancellationToken);
        var warehouseId = await context.Warehouses.AsNoTracking()
            .Where(warehouse => warehouse.CompanyId == companyId)
            .OrderBy(warehouse => warehouse.Code)
            .Select(warehouse => (int?)warehouse.Id)
            .FirstOrDefaultAsync(cancellationToken);
        var cardIds = cards.Select(card => card.Id).ToList();
        var bundleIds = cards.Where(card => card.IsBundle).Select(card => card.Id).ToList();
        var recipe = bundleIds.Count == 0
            ? []
            : await context.ProductBundleItems.AsNoTracking()
                .Where(item => bundleIds.Contains(item.BundleStockCardId))
                .ToListAsync(cancellationToken);
        var stockIds = cardIds.Concat(recipe.Select(item => item.ComponentStockCardId)).Distinct().ToList();
        var balances = warehouseId is null
            ? []
            : await context.StockBalances.AsNoTracking()
                .Where(balance => balance.WarehouseId == warehouseId && stockIds.Contains(balance.StockCardId))
                .ToListAsync(cancellationToken);
        var listings = await context.B2CProductListings.AsNoTracking()
            .Where(listing => cardIds.Contains(listing.ProductId))
            .ToListAsync(cancellationToken);
        var company = await context.Companies.AsNoTracking().OrderBy(item => item.Id).FirstOrDefaultAsync(cancellationToken);
        var config = await context.B2CIntegrationConfigs.AsNoTracking()
            .SingleOrDefaultAsync(item => item.CompanyId == companyId, cancellationToken);
        var covers = await context.ProductImages.AsNoTracking()
            .Where(image => cardIds.Contains(image.ProductId))
            .OrderByDescending(image => image.IsCover)
            .ThenBy(image => image.DisplayOrder)
            .ToListAsync(cancellationToken);
        var utcNow = DateTimeOffset.UtcNow;
        var campaigns = await CampaignCatalog.LoadActiveAsync(context, companyId, CampaignChannelScope.B2COnly, utcNow, cancellationToken);
        var onHand = await CampaignCatalog.OnHandByCardAsync(context, companyId, cardIds, cancellationToken);

        return new StorefrontStockSnapshot
        {
            WarehouseId = warehouseId,
            Balances = balances,
            Recipe = recipe,
            Listings = listings.ToDictionary(listing => listing.ProductId),
            Covers = covers,
            Campaigns = campaigns,
            OnHandByCard = onHand,
            UtcNow = utcNow,
            HideUncategorizedProducts = config?.HideUncategorizedProducts ?? company?.HideUncategorizedProducts ?? true,
            HideOutOfStockProducts = company?.HideOutOfStockProducts ?? true,
            IsStorefrontActive = config?.IsStorefrontActive ?? true,
            UseStorePriceWhenB2CPriceZero = config?.UseStorePriceWhenB2CPriceZero ?? true,
            SafetyStockBuffer = config?.SafetyStockBuffer ?? company?.SafetyStockBuffer ?? 0,
            FreeShippingThreshold = company?.B2CFreeShippingThreshold ?? 0m
        };
    }

    public static async Task<IReadOnlyList<StorefrontProductDto>> VisibleAsync(
        IApplicationDbContext context,
        CancellationToken cancellationToken)
    {
        var companyId = await context.Companies.AsNoTracking().Select(company => company.Id).FirstAsync(cancellationToken);
        await B2CIsolatedStore.EnsureSeededAsync(context, companyId, cancellationToken);
        var config = await context.B2CIntegrationConfigs.AsNoTracking()
            .SingleOrDefaultAsync(item => item.CompanyId == companyId, cancellationToken);
        if (config is { IsStorefrontActive: false })
        {
            return [];
        }

        var publishedIds = await context.B2CProductListings.AsNoTracking()
            .Where(listing => listing.IsPublished)
            .Select(listing => listing.ProductId)
            .ToListAsync(cancellationToken);
        var cards = await context.StockCards.AsNoTracking()
            .Include(card => card.Category)
            .Where(card => card.IsActive && publishedIds.Contains(card.Id) && card.Slug != null)
            .ToListAsync(cancellationToken);
        if (cards.Count == 0)
        {
            return [];
        }

        var snapshot = await LoadAsync(context, cards, cancellationToken);
        return cards
            .Select(card => (card, item: ToListItem(card, snapshot)))
            .Where(row => !snapshot.HideUncategorizedProducts || !StorefrontCatalog.IsUncategorized(row.card.Category))
            .Where(row => !snapshot.HideOutOfStockProducts || row.item.Quantity > 0)
            .Select(row => row.item)
            .OrderByDescending(item => item.IsFeatured)
            .ThenBy(item => item.DisplayOrder)
            .ThenByDescending(item => item.Created)
            .ToList();
    }

    public static StorefrontProductDto ToListItem(StockCard card, StorefrontStockSnapshot snapshot)
    {
        snapshot.Listings.TryGetValue(card.Id, out var listing);
        var images = snapshot.Covers.Where(image => image.ProductId == card.Id).ToList();
        var cover = images.FirstOrDefault(image => image.IsCover) ?? images.FirstOrDefault();
        var hover = images.FirstOrDefault(image => cover is not null && image.ImageUrl != cover.ImageUrl);
        var useStoreFallback = snapshot.UseStorePriceWhenB2CPriceZero;
        var baseSale = listing is { B2CPrice: > 0 }
            ? listing.B2CPrice
            : useStoreFallback
                ? StorefrontCatalog.SalePrice(card)
                : listing?.B2CPrice ?? 0m;
        var baseCompare = listing?.CompareAtPrice
            ?? (useStoreFallback ? StorefrontCatalog.CompareAtPrice(card) : null);
        var campaign = CampaignPricing.ApplyBest(
            baseSale,
            card,
            snapshot.Campaigns,
            snapshot.OnHandByCard,
            snapshot.UtcNow,
            CampaignChannelScope.B2COnly);
        var sale = campaign.SalePrice;
        var compare = campaign.CompareAtPrice is decimal campaignCompare
            ? Math.Max(campaignCompare, baseCompare ?? campaignCompare)
            : baseCompare;
        return new StorefrontProductDto
        {
            Id = card.Id,
            Slug = card.Slug ?? string.Empty,
            Name = string.IsNullOrWhiteSpace(listing?.CustomTitle) ? card.Name : listing!.CustomTitle!,
            Code = card.Code,
            CategoryId = card.CategoryId,
            CategoryName = card.Category.Name,
            Barcode = card.Barcode,
            SalePrice = sale,
            CompareAtPrice = compare,
            Quantity = StorefrontCatalog.Quantity(card, snapshot.WarehouseId, snapshot.Balances, snapshot.Recipe, snapshot.SafetyStockBuffer),
            IsFeatured = listing?.IsFeatured ?? card.IsFeaturedOnB2C,
            IsBundle = card.IsBundle,
            DisplayOrder = listing?.DisplayOrder ?? card.B2CDisplayOrder,
            Created = card.Created,
            CoverImageUrl = cover?.ImageUrl,
            HoverImageUrl = hover?.ImageUrl,
            CampaignName = campaign.CampaignName
        };
    }
}
