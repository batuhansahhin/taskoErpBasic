using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;

namespace Tasko.Application.Inventory.StockCards.Queries.GetStockCardPrices;

[Authorize(Roles = RoleSets.InventoryRead)]
public record GetStockCardPricesQuery(int StockCardId, PriceKind Kind) : IRequest<IReadOnlyList<StockCardPriceDto>>;

public class GetStockCardPricesQueryHandler : IRequestHandler<GetStockCardPricesQuery, IReadOnlyList<StockCardPriceDto>>
{
    private readonly IApplicationDbContext _context;

    public GetStockCardPricesQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<StockCardPriceDto>> Handle(GetStockCardPricesQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var card = await _context.StockCards
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == request.StockCardId && item.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.StockCardId, card);

        return await _context.StockCardPrices
            .AsNoTracking()
            .Where(price => price.StockCardId == request.StockCardId && price.Kind == request.Kind)
            .OrderByDescending(price => price.ValidFrom)
            .ThenByDescending(price => price.Id)
            .Select(price => new StockCardPriceDto
            {
                Id = price.Id,
                Kind = price.Kind,
                CurrencyCode = price.CurrencyCode,
                Amount = price.Amount,
                ValidFrom = price.ValidFrom,
                SupplierId = price.SupplierId,
                SupplierName = price.Supplier == null ? string.Empty : price.Supplier.Name,
                CustomerId = price.CustomerId,
                CustomerName = price.Customer == null ? string.Empty : price.Customer.Name
            })
            .ToListAsync(cancellationToken);
    }
}
