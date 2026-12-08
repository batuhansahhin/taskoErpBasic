using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;

namespace Tasko.Application.Inventory.StockCategories.Queries.GetStockCategories;

[Authorize(Roles = RoleSets.InventoryRead)]
public record GetStockCategoriesQuery : IRequest<IReadOnlyList<StockCategoryListItemDto>>;

public class StockCategoryListItemDto
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public int? ParentCategoryId { get; init; }

    public string ParentName { get; init; } = string.Empty;

    public StockCardType CardType { get; init; }

    public string UnitCode { get; init; } = string.Empty;

    public bool CanPurchase { get; init; }

    public bool CanSell { get; init; }

    public decimal PurchaseVatRate { get; init; }

    public decimal SalesVatRate { get; init; }

    public decimal DefaultVatRate { get; init; }

    public decimal DefaultPackagingCost { get; init; }

    public decimal DefaultCommissionRate { get; init; }
}

public class GetStockCategoriesQueryHandler : IRequestHandler<GetStockCategoriesQuery, IReadOnlyList<StockCategoryListItemDto>>
{
    private readonly IApplicationDbContext _context;

    public GetStockCategoriesQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<StockCategoryListItemDto>> Handle(GetStockCategoriesQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        return await _context.StockCategories
            .AsNoTracking()
            .Where(category => category.CompanyId == companyId)
            .OrderBy(category => category.Code)
            .Select(category => new StockCategoryListItemDto
            {
                Id = category.Id,
                Code = category.Code,
                Name = category.Name,
                ParentCategoryId = category.ParentId,
                ParentName = category.Parent != null ? category.Parent.Name : string.Empty,
                CardType = category.CardType,
                UnitCode = category.UnitCode,
                CanPurchase = category.CanPurchase,
                CanSell = category.CanSell,
                PurchaseVatRate = category.PurchaseVatRate,
                SalesVatRate = category.SalesVatRate,
                DefaultVatRate = category.DefaultVatRate,
                DefaultPackagingCost = category.DefaultPackagingCost,
                DefaultCommissionRate = category.DefaultCommissionRate
            })
            .ToListAsync(cancellationToken);
    }
}
