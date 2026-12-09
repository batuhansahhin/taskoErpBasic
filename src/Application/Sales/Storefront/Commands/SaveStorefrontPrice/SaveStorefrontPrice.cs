using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Sales.Storefront.Commands.SaveStorefrontPrice;

[Authorize(Roles = RoleSets.Channels)]
public record SaveStorefrontPriceCommand : IRequest
{
    public int StockCardId { get; init; }

    public decimal SalePrice { get; init; }
}

public class SaveStorefrontPriceCommandValidator : AbstractValidator<SaveStorefrontPriceCommand>
{
    public SaveStorefrontPriceCommandValidator()
    {
        RuleFor(command => command.StockCardId).GreaterThan(0);
        RuleFor(command => command.SalePrice).GreaterThanOrEqualTo(0).WithMessage("Vitrin fiyatı negatif olamaz.");
    }
}

public class SaveStorefrontPriceCommandHandler : IRequestHandler<SaveStorefrontPriceCommand>
{
    private readonly IApplicationDbContext _context;

    public SaveStorefrontPriceCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(SaveStorefrontPriceCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var card = await _context.StockCards
            .SingleOrDefaultAsync(item => item.Id == request.StockCardId && item.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.StockCardId, card);

        card.WebPrice = request.SalePrice;
        var listing = await _context.B2CProductListings
            .SingleOrDefaultAsync(item => item.ProductId == card.Id, cancellationToken);
        if (listing is not null)
        {
            listing.B2CPrice = request.SalePrice;
        }

        await _context.SaveChangesAsync(cancellationToken);
    }
}
