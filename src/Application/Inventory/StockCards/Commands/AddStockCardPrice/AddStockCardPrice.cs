using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Inventory.StockCards.Commands.AddStockCardPrice;

[Authorize(Roles = RoleSets.InventoryWrite)]
public record AddStockCardPriceCommand : IRequest<int>
{
    public int StockCardId { get; init; }

    public PriceKind Kind { get; init; }

    public string CurrencyCode { get; init; } = string.Empty;

    public decimal Amount { get; init; }

    public DateOnly ValidFrom { get; init; }

    public int? SupplierId { get; init; }

    public int? CustomerId { get; init; }
}

public class AddStockCardPriceCommandHandler : IRequestHandler<AddStockCardPriceCommand, int>
{
    private readonly IApplicationDbContext _context;

    public AddStockCardPriceCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(AddStockCardPriceCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var card = await _context.StockCards
            .SingleOrDefaultAsync(item => item.Id == request.StockCardId && item.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.StockCardId, card);

        var price = new StockCardPrice
        {
            CompanyId = companyId,
            StockCardId = card.Id,
            Kind = request.Kind,
            CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant(),
            Amount = request.Amount,
            ValidFrom = request.ValidFrom,
            SupplierId = request.Kind == PriceKind.Purchase && request.SupplierId is > 0 ? request.SupplierId : null,
            CustomerId = request.Kind == PriceKind.Sales && request.CustomerId is > 0 ? request.CustomerId : null
        };

        _context.StockCardPrices.Add(price);
        await _context.SaveChangesAsync(cancellationToken);

        return price.Id;
    }
}
