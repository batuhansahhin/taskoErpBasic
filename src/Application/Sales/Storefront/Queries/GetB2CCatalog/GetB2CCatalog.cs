using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Sales.Storefront;
using Tasko.Application.Sales.Storefront.Queries.GetStorefrontCatalog;

namespace Tasko.Application.Sales.Storefront.Queries.GetB2CCatalog;

[Authorize(Roles = RoleSets.Channels)]
public record GetB2CCatalogQuery : IRequest<IReadOnlyList<B2CCatalogItemDto>>;

public class B2CCatalogItemDto
{
    public int StockCardId { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public int CategoryId { get; init; }

    public string CategoryName { get; init; } = string.Empty;

    public bool IsUncategorized { get; init; }

    public decimal OnHand { get; init; }

    public decimal StorefrontQuantity { get; init; }

    public bool IsPublished { get; init; }

    public decimal SalePrice { get; init; }

    public bool IsFeatured { get; init; }

    public int DisplayOrder { get; init; }

    public IReadOnlyList<string> VisibilityWarnings { get; init; } = [];
}

public class GetB2CCatalogQueryHandler : IRequestHandler<GetB2CCatalogQuery, IReadOnlyList<B2CCatalogItemDto>>
{
    private readonly IApplicationDbContext _context;

    public GetB2CCatalogQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<B2CCatalogItemDto>> Handle(GetB2CCatalogQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        await B2CIsolatedStore.EnsureSeededAsync(_context, companyId, cancellationToken);

        var company = await _context.Companies.AsNoTracking().SingleAsync(item => item.Id == companyId, cancellationToken);
        var config = await _context.B2CIntegrationConfigs.AsNoTracking()
            .SingleOrDefaultAsync(item => item.CompanyId == companyId, cancellationToken);
        var safetyBuffer = config?.SafetyStockBuffer ?? company.SafetyStockBuffer;
        var cards = await _context.StockCards.AsNoTracking()
            .Include(card => card.Category)
            .Where(card => card.CompanyId == companyId && card.IsActive && card.CanSell)
            .ToListAsync(cancellationToken);
        var listings = await _context.B2CProductListings.AsNoTracking()
            .Where(listing => cards.Select(card => card.Id).Contains(listing.ProductId))
            .ToListAsync(cancellationToken);
        var listingByProduct = listings.ToDictionary(listing => listing.ProductId);
        var snapshot = cards.Count == 0
            ? null
            : await StorefrontStock.LoadAsync(_context, cards, cancellationToken);

        return cards
            .OrderBy(card => listingByProduct.TryGetValue(card.Id, out var listing) ? listing.DisplayOrder : card.B2CDisplayOrder)
            .ThenBy(card => card.Code)
            .Select(card =>
            {
                listingByProduct.TryGetValue(card.Id, out var listing);
                var onHand = snapshot is null
                    ? 0m
                    : StorefrontCatalog.Quantity(card, snapshot.WarehouseId, snapshot.Balances, snapshot.Recipe);
                var sellable = onHand - safetyBuffer;
                if (sellable < 0)
                {
                    sellable = 0m;
                }

                var uncategorized = StorefrontCatalog.IsUncategorized(card.Category);
                var isPublished = listing?.IsPublished ?? card.IsPublishedOnB2C;
                var warnings = new List<string>();
                if (!isPublished)
                {
                    warnings.Add("Yayında değil");
                }

                if (uncategorized)
                {
                    warnings.Add("Kategorisiz");
                }

                if (sellable <= 0)
                {
                    warnings.Add("Stok 0");
                }

                return new B2CCatalogItemDto
                {
                    StockCardId = card.Id,
                    Code = card.Code,
                    Name = listing?.CustomTitle ?? card.Name,
                    CategoryId = card.CategoryId,
                    CategoryName = card.Category.Name,
                    IsUncategorized = uncategorized,
                    OnHand = onHand,
                    StorefrontQuantity = sellable,
                    IsPublished = isPublished,
                    SalePrice = listing?.B2CPrice ?? 0m,
                    IsFeatured = listing?.IsFeatured ?? card.IsFeaturedOnB2C,
                    DisplayOrder = listing?.DisplayOrder ?? card.B2CDisplayOrder,
                    VisibilityWarnings = warnings
                };
            }).ToList();
    }
}
