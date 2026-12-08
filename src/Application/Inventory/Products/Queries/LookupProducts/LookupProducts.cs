using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Inventory.Products.Queries.LookupProducts;

public enum ProductLookupKind
{
    All,
    Single,
    Variant,
    Bundle
}

[Authorize(Roles = RoleSets.InventoryRead)]
public record LookupProductsQuery(string? Search, int? CategoryId, ProductLookupKind Type) : IRequest<IReadOnlyList<ProductLookupDto>>;

public class ProductLookupDto
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string? Barcode { get; init; }

    public int CategoryId { get; init; }

    public string CategoryName { get; init; } = string.Empty;

    public string ProductType { get; init; } = string.Empty;

    public bool IsBundle { get; init; }

    public int? ParentProductId { get; init; }

    public decimal EffectiveUnitCost { get; set; }
}

public class LookupProductsQueryHandler : IRequestHandler<LookupProductsQuery, IReadOnlyList<ProductLookupDto>>
{
    private readonly IApplicationDbContext _context;

    public LookupProductsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<ProductLookupDto>> Handle(LookupProductsQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var query = _context.StockCards.AsNoTracking().Where(card => card.CompanyId == companyId && card.IsActive);

        query = request.Type switch
        {
            ProductLookupKind.Single => query.Where(card => card.ParentProductId == null && !card.IsBundle),
            ProductLookupKind.Variant => query.Where(card => card.ParentProductId != null),
            ProductLookupKind.Bundle => query.Where(card => card.IsBundle),
            _ => query
        };

        if (request.CategoryId is > 0)
        {
            query = query.Where(card => card.CategoryId == request.CategoryId);
        }

        var term = request.Search?.Trim().ToLower();
        if (!string.IsNullOrEmpty(term))
        {
            query = query.Where(card =>
                card.Name.ToLower().Contains(term)
                || card.Code.ToLower().Contains(term)
                || (card.Barcode != null && card.Barcode.ToLower().Contains(term)));
        }

        var cards = await query
            .OrderBy(card => card.Code)
            .Take(40)
            .Select(card => new ProductLookupDto
            {
                Id = card.Id,
                Code = card.Code,
                Name = card.Name,
                Barcode = card.Barcode,
                CategoryId = card.CategoryId,
                CategoryName = card.Category.Name,
                ProductType = card.IsBundle ? "Bundle" : card.ParentProductId != null ? "Variant" : "Single",
                IsBundle = card.IsBundle,
                ParentProductId = card.ParentProductId
            })
            .ToListAsync(cancellationToken);

        if (cards.Count == 0)
        {
            return cards;
        }

        var warehouseId = await _context.Warehouses.AsNoTracking()
            .Where(item => item.CompanyId == companyId)
            .OrderBy(item => item.Code)
            .Select(item => (int?)item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (warehouseId is null)
        {
            return cards;
        }

        var cardIds = cards.Select(card => card.Id).ToList();
        var bundleIds = cards.Where(card => card.IsBundle).Select(card => card.Id).ToList();
        var recipes = bundleIds.Count == 0
            ? []
            : await _context.ProductBundleItems.AsNoTracking()
                .Where(item => bundleIds.Contains(item.BundleStockCardId))
                .Select(item => new { item.BundleStockCardId, item.ComponentStockCardId, item.Quantity })
                .ToListAsync(cancellationToken);

        var costIds = cardIds.Concat(recipes.Select(item => item.ComponentStockCardId)).Distinct().ToList();
        var costs = await _context.StockBalances.AsNoTracking()
            .Where(balance => balance.CompanyId == companyId
                && balance.WarehouseId == warehouseId
                && costIds.Contains(balance.StockCardId))
            .Select(balance => new { balance.StockCardId, balance.AverageUnitCost })
            .ToListAsync(cancellationToken);

        decimal UnitCost(int stockCardId) =>
            costs.SingleOrDefault(cost => cost.StockCardId == stockCardId)?.AverageUnitCost ?? 0m;

        foreach (var card in cards)
        {
            card.EffectiveUnitCost = card.IsBundle
                ? recipes.Where(item => item.BundleStockCardId == card.Id).Sum(item => item.Quantity * UnitCost(item.ComponentStockCardId))
                : UnitCost(card.Id);
        }

        return cards;
    }
}
