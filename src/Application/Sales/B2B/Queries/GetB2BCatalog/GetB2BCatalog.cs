using Tasko.Application.Common.Security;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Sales.Storefront;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.B2B.Queries.GetB2BCatalog;

[PortalAuthorize(PortalAudience.Dealer)]
public record GetB2BCatalogQuery : IRequest<IReadOnlyList<B2BCatalogItemDto>>;

public class B2BCatalogItemDto
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public decimal B2BWholesalePrice { get; init; }

    public int B2BMinOrderQuantity { get; init; }

    public decimal Quantity { get; init; }
}

public class GetB2BCatalogQueryHandler : IRequestHandler<GetB2BCatalogQuery, IReadOnlyList<B2BCatalogItemDto>>
{
    private readonly IPortalUser _portal;
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;

    public GetB2BCatalogQueryHandler(IApplicationDbContext context, IPortalUser portal, TimeProvider timeProvider)
    {
        _portal = portal;
        _timeProvider = timeProvider;
        _context = context;
    }

    public async Task<IReadOnlyList<B2BCatalogItemDto>> Handle(GetB2BCatalogQuery request, CancellationToken cancellationToken)
    {
        var dealer = await B2BDealers.RequireAsync(_context, _portal.DealerCustomerId, cancellationToken);
        var cards = await _context.StockCards.AsNoTracking()
            .Where(card => card.IsActive && card.IsPublishedOnB2B)
            .OrderBy(card => card.Code)
            .ToListAsync(cancellationToken);
        var snapshot = await B2BStock.LoadAsync(_context, cards, cancellationToken);
        var today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        var prices = await B2BDealerPrices.LoadAsync(_context, dealer, today, cards, cancellationToken);
        return cards.Select(card => new B2BCatalogItemDto
        {
            Id = card.Id,
            Code = card.Code,
            Name = card.Name,
            B2BWholesalePrice = prices[card.Id],
            B2BMinOrderQuantity = card.B2BMinOrderQuantity < 1 ? 1 : card.B2BMinOrderQuantity,
            Quantity = StorefrontCatalog.Quantity(card, snapshot.WarehouseId, snapshot.Balances, snapshot.Recipe)
        }).ToList();
    }
}

internal sealed class B2BStockSnapshot
{
    public int? WarehouseId { get; init; }

    public List<StockBalance> Balances { get; init; } = [];

    public List<ProductBundleItem> Recipe { get; init; } = [];
}

internal static class B2BStock
{
    public static async Task<B2BStockSnapshot> LoadAsync(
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
        return new B2BStockSnapshot
        {
            WarehouseId = warehouseId,
            Balances = balances,
            Recipe = recipe
        };
    }
}
