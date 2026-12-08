using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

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

        var row = await _context.ProductChannelPrices
            .SingleOrDefaultAsync(item => item.StockCardId == card.Id && item.Channel == SalesChannel.B2C, cancellationToken);
        if (row is null)
        {
            row = new ProductChannelPrice
            {
                CompanyId = companyId,
                StockCardId = card.Id,
                Channel = SalesChannel.B2C
            };
            _context.ProductChannelPrices.Add(row);
        }

        row.SalePrice = request.SalePrice;
        row.VatRate = card.SalesVatRate;
        row.IsActive = request.SalePrice > 0;
        await _context.SaveChangesAsync(cancellationToken);
    }
}
