using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Inventory.StockCards.Queries.GetStockCards;

[Authorize(Roles = RoleSets.InventoryRead)]
public record GetStockCardsQuery : IRequest<IReadOnlyList<StockCardListItemDto>>;

public class GetStockCardsQueryHandler : IRequestHandler<GetStockCardsQuery, IReadOnlyList<StockCardListItemDto>>
{
    private readonly IApplicationDbContext _context;

    public GetStockCardsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<StockCardListItemDto>> Handle(GetStockCardsQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);

        var cards = await _context.StockCards
            .AsNoTracking()
            .Where(card => card.CompanyId == companyId)
            .OrderBy(card => card.Code)
            .Select(card => new StockCardListItemDto
            {
                Id = card.Id,
                Code = card.Code,
                Name = card.Name,
                Barcode = card.Barcode ?? string.Empty,
                ParentProductId = card.ParentProductId,
                ParentName = card.Parent != null ? card.Parent.Name : string.Empty,
                Color = card.Color ?? string.Empty,
                Size = card.Size ?? string.Empty,
                IsBundle = card.IsBundle,
                CategoryCode = card.Category.Code,
                UnitCode = card.UnitCode,
                CardType = card.CardType,
                CanPurchase = card.CanPurchase,
                CanSell = card.CanSell,
                PurchaseVatRate = card.PurchaseVatRate,
                SalesVatRate = card.SalesVatRate,
                PurchasePrice = card.PurchasePrice,
                StorePrice = card.StorePrice,
                WebPrice = card.WebPrice,
                DealerPrice = card.DealerPrice
            })
            .ToListAsync(cancellationToken);

        var onHand = await _context.StockBalances
            .AsNoTracking()
            .Where(balance => balance.CompanyId == companyId)
            .GroupBy(balance => balance.StockCardId)
            .Select(group => new { StockCardId = group.Key, Quantity = group.Sum(item => item.Quantity) })
            .ToListAsync(cancellationToken);
        var onHandByCard = onHand.ToDictionary(row => row.StockCardId, row => row.Quantity);

        foreach (var card in cards)
        {
            card.OnHand = onHandByCard.GetValueOrDefault(card.Id);
        }

        return cards;
    }
}
