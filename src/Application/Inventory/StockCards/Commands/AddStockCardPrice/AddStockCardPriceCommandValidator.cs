using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Enums;
using Tasko.Domain.Inventory;

namespace Tasko.Application.Inventory.StockCards.Commands.AddStockCardPrice;

public class AddStockCardPriceCommandValidator : AbstractValidator<AddStockCardPriceCommand>
{
    private readonly IApplicationDbContext _context;

    public AddStockCardPriceCommandValidator(IApplicationDbContext context)
    {
        _context = context;

        RuleFor(v => v.StockCardId)
            .GreaterThan(0)
            .WithMessage("Stok kartı seçin.");

        RuleFor(v => v.StockCardId)
            .MustAsync(CardExists)
            .When(v => v.StockCardId > 0)
            .WithMessage("Stok kartı bulunamadı.");

        RuleFor(v => v.Kind)
            .IsInEnum()
            .WithMessage("Fiyat türü satınalma veya satış olmalı.");

        RuleFor(v => v.CurrencyCode)
            .Must(StockPriceCurrencies.IsKnown)
            .WithMessage("Para birimi TRY, USD veya EUR olmalı.");

        RuleFor(v => v.Amount)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Fiyat negatif olamaz.");

        RuleFor(v => v.ValidFrom)
            .Must(date => date != default)
            .WithMessage("Başlangıç tarihi zorunludur.");

        RuleFor(v => v.CustomerId)
            .Null()
            .When(v => v.Kind == PriceKind.Purchase)
            .WithMessage("Satınalma fiyatı müşteri taşımaz.");

        RuleFor(v => v.SupplierId)
            .Null()
            .When(v => v.Kind == PriceKind.Sales)
            .WithMessage("Satış fiyatı tedarikçi taşımaz.");

        RuleFor(v => v.SupplierId)
            .MustAsync((id, cancellationToken) => PartyExists(id, supplier: true, cancellationToken))
            .When(v => v.Kind == PriceKind.Purchase && v.SupplierId is > 0)
            .WithMessage("Tedarikçi bulunamadı.");

        RuleFor(v => v.CustomerId)
            .MustAsync((id, cancellationToken) => PartyExists(id, supplier: false, cancellationToken))
            .When(v => v.Kind == PriceKind.Sales && v.CustomerId is > 0)
            .WithMessage("Müşteri bulunamadı.");
    }

    private async Task<bool> PartyExists(int? partyId, bool supplier, CancellationToken cancellationToken)
    {
        if (partyId is null or <= 0)
        {
            return false;
        }

        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        return supplier
            ? await _context.Suppliers.AnyAsync(item => item.Id == partyId && item.CompanyId == companyId, cancellationToken)
            : await _context.Customers.AnyAsync(item => item.Id == partyId && item.CompanyId == companyId, cancellationToken);
    }

    private async Task<bool> CardExists(int stockCardId, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);

        return await _context.StockCards.AnyAsync(
            card => card.Id == stockCardId && card.CompanyId == companyId,
            cancellationToken);
    }
}
