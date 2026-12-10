using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Enums;
using Tasko.Domain.Inventory;

namespace Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;

public class CreateStockEntryCommandValidator : AbstractValidator<CreateStockEntryCommand>
{
    private readonly IApplicationDbContext _context;

    public CreateStockEntryCommandValidator(IApplicationDbContext context)
    {
        _context = context;

        RuleFor(v => v.DocumentType)
            .Must(DocumentPostingRules.IsDefined)
            .WithMessage("Belge tipi için işleme kuralı yok.")
            .NotEqual(StockDocumentType.StoreSale)
            .WithMessage("Satış fişi Mağaza Satışı ekranından oluşturulur.")
            .NotEqual(StockDocumentType.ReturnIn)
            .WithMessage("İade fişi İade İşlemleri'nden satış belgesine bağlı açılır.");

        RuleFor(v => v.DocumentDate)
            .Must(date => date != default)
            .WithMessage("Belge tarihi zorunludur.");

        RuleFor(v => v.WarehouseId)
            .GreaterThan(0)
            .WithMessage("Depo seçin.");

        RuleFor(v => v.WarehouseId)
            .MustAsync(WarehouseExists)
            .When(v => v.WarehouseId > 0)
            .WithMessage("Depo bulunamadı.");

        RuleFor(v => v.Description)
            .MaximumLength(500);

        RuleFor(v => v.Lines)
            .NotEmpty()
            .WithMessage("En az bir satır girin.");

        RuleForEach(v => v.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.Quantity)
                .GreaterThan(0)
                .WithMessage("Miktar sıfırdan büyük olmalı.");

            line.RuleFor(l => l.UnitCost)
                .GreaterThanOrEqualTo(0)
                .WithMessage("Birim maliyet negatif olamaz.");

            line.RuleFor(l => l.Note)
                .MaximumLength(250)
                .WithMessage("Satır notu en fazla 250 karakter olabilir.");
        });

        RuleForEach(v => v.Lines)
            .MustAsync((line, cancellationToken) => ActiveStockCard(line.StockCardId, cancellationToken))
            .When(v => v.Lines.Count > 0)
            .WithMessage("Stok kartı bulunamadı.");
    }

    private async Task<bool> WarehouseExists(int warehouseId, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);

        return await _context.Warehouses.AnyAsync(
            w => w.Id == warehouseId && w.CompanyId == companyId,
            cancellationToken);
    }

    private async Task<bool> ActiveStockCard(int stockCardId, CancellationToken cancellationToken)
    {
        if (stockCardId <= 0)
        {
            return false;
        }

        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);

        return await _context.StockCards.AnyAsync(
            c => c.Id == stockCardId && c.CompanyId == companyId && c.IsActive,
            cancellationToken);
    }
}
