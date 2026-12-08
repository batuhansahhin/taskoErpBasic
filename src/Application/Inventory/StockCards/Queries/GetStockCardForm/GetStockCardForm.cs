using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Inventory.StockCards.Queries.GetStockCardForm;

[Authorize(Roles = RoleSets.InventoryRead)]
public record GetStockCardFormQuery : IRequest<StockCardFormDto>;

public class GetStockCardFormQueryHandler : IRequestHandler<GetStockCardFormQuery, StockCardFormDto>
{
    private readonly IApplicationDbContext _context;

    public GetStockCardFormQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<StockCardFormDto> Handle(GetStockCardFormQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var categories = await _context.StockCategories
            .AsNoTracking()
            .Where(category => category.CompanyId == companyId)
            .OrderBy(category => category.Code)
            .ToListAsync(cancellationToken);

        var options = new List<StockCategoryOptionDto>(categories.Count);
        foreach (var category in categories)
        {
            options.Add(new StockCategoryOptionDto
            {
                Id = category.Id,
                Code = category.Code,
                Name = category.Name,
                Title = $"{category.Code} — {category.Name}",
                CardType = category.CardType,
                UnitCode = category.UnitCode,
                CanPurchase = category.CanPurchase,
                CanSell = category.CanSell,
                PurchaseVatRate = category.PurchaseVatRate,
                SalesVatRate = category.SalesVatRate,
                DefaultVatRate = category.DefaultVatRate,
                DefaultPackagingCost = category.DefaultPackagingCost,
                DefaultCommissionRate = category.DefaultCommissionRate,
                NextCode = await StockCardNumbers.PeekAsync(_context, companyId, category.Code, cancellationToken)
            });
        }

        return new StockCardFormDto { Categories = options };
    }
}
