using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;

namespace Tasko.Application.Inventory.StockCards.Commands.AddSalesPlace;

public class AddSalesPlaceCommandValidator : AbstractValidator<AddSalesPlaceCommand>
{
    private readonly IApplicationDbContext _context;

    public AddSalesPlaceCommandValidator(IApplicationDbContext context)
    {
        _context = context;

        RuleFor(v => v.CustomerId)
            .MustAsync(CustomerExists)
            .WithMessage("Müşteri bulunamadı.");

        RuleFor(v => v.StockCardId)
            .MustAsync(CardExists)
            .WithMessage("Stok kartı bulunamadı.");

        RuleFor(v => v.CustomerStockCode)
            .NotEmpty()
            .WithMessage("Müşteri stok kodu zorunludur.")
            .MaximumLength(64);

        RuleFor(v => v)
            .MustAsync(NotAlreadyLinked)
            .WithMessage("Bu müşteri kartta satış yeri olarak duruyor.");
    }

    private async Task<bool> CustomerExists(int customerId, CancellationToken cancellationToken)
    {
        if (customerId <= 0) return false;
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        return await _context.Customers.AnyAsync(item => item.Id == customerId && item.CompanyId == companyId, cancellationToken);
    }

    private async Task<bool> CardExists(int stockCardId, CancellationToken cancellationToken)
    {
        if (stockCardId <= 0) return false;
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        return await _context.StockCards.AnyAsync(item => item.Id == stockCardId && item.CompanyId == companyId, cancellationToken);
    }

    private async Task<bool> NotAlreadyLinked(AddSalesPlaceCommand command, CancellationToken cancellationToken)
    {
        return !await _context.StockSalesPlaces.AnyAsync(
            place => place.StockCardId == command.StockCardId && place.CustomerId == command.CustomerId,
            cancellationToken);
    }
}
