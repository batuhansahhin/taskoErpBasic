using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;

namespace Tasko.Application.Inventory.StockCards.Commands.AddSupplyPlace;

public class AddSupplyPlaceCommandValidator : AbstractValidator<AddSupplyPlaceCommand>
{
    private readonly IApplicationDbContext _context;

    public AddSupplyPlaceCommandValidator(IApplicationDbContext context)
    {
        _context = context;

        RuleFor(v => v.SupplierId)
            .MustAsync(SupplierExists)
            .WithMessage("Tedarikçi bulunamadı.");

        RuleFor(v => v.StockCardId)
            .MustAsync(CardExists)
            .WithMessage("Stok kartı bulunamadı.");

        RuleFor(v => v.SupplierStockCode)
            .NotEmpty()
            .WithMessage("Tedarikçi stok kodu zorunludur.")
            .MaximumLength(64);

        RuleFor(v => v)
            .MustAsync(NotAlreadyLinked)
            .WithMessage("Bu tedarikçi kartta temin yeri olarak duruyor.");
    }

    private async Task<bool> SupplierExists(int supplierId, CancellationToken cancellationToken)
    {
        if (supplierId <= 0) return false;
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        return await _context.Suppliers.AnyAsync(item => item.Id == supplierId && item.CompanyId == companyId, cancellationToken);
    }

    private async Task<bool> CardExists(int stockCardId, CancellationToken cancellationToken)
    {
        if (stockCardId <= 0) return false;
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        return await _context.StockCards.AnyAsync(item => item.Id == stockCardId && item.CompanyId == companyId, cancellationToken);
    }

    private async Task<bool> NotAlreadyLinked(AddSupplyPlaceCommand command, CancellationToken cancellationToken)
    {
        return !await _context.StockSupplyPlaces.AnyAsync(
            place => place.StockCardId == command.StockCardId && place.SupplierId == command.SupplierId,
            cancellationToken);
    }
}
