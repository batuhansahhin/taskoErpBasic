using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Enums;
using Tasko.Domain.Inventory;

namespace Tasko.Application.Inventory.StockCards.Commands.CreateStockCard;

public class CreateStockCardCommandValidator : AbstractValidator<CreateStockCardCommand>
{
    private readonly IApplicationDbContext _context;

    public CreateStockCardCommandValidator(IApplicationDbContext context)
    {
        _context = context;

        RuleFor(v => v.CategoryId)
            .GreaterThan(0)
            .WithMessage("Kategori seçin.");

        RuleFor(v => v.CategoryId)
            .MustAsync(CategoryExists)
            .When(v => v.CategoryId > 0)
            .WithMessage("Kategori bulunamadı.");

        RuleFor(v => v.Name)
            .NotEmpty()
            .WithMessage("Stok adı zorunludur.")
            .MaximumLength(200);

        RuleFor(v => v.Barcode)
            .MaximumLength(32)
            .WithMessage("Barkod 32 karakteri aşamaz.");

        RuleFor(v => v.Barcode)
            .MustAsync(BarcodeIsFree)
            .When(v => !string.IsNullOrWhiteSpace(v.Barcode))
            .WithMessage("Bu barkod başka bir stok kartında duruyor.");

        RuleFor(v => v.ExtraBarcodes)
            .Must(items => items is null || items.All(item => item is null || item.Trim().Length <= 32))
            .WithMessage("Ek barkod 32 karakteri aşamaz.");

        RuleFor(v => v)
            .Must(BarcodesAreDistinct)
            .WithMessage("Ana barkod ve ek barkodlar birbirinden farklı olmalı.");

        RuleFor(v => v)
            .MustAsync((command, cancellationToken) => ExtraBarcodesAreFree(command, cancellationToken))
            .When(v => v.ExtraBarcodes is { Count: > 0 })
            .WithMessage("Ek barkod başka bir stok kartında duruyor.");

        RuleFor(v => v.CriticalStockLevel)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Kritik stok eşiği sıfırdan küçük olamaz.");

        RuleFor(v => v.MaxStockLevel)
            .GreaterThanOrEqualTo(0)
            .When(v => v.MaxStockLevel.HasValue)
            .WithMessage("Maksimum stok sıfırdan küçük olamaz.");

        RuleFor(v => v.Description)
            .MaximumLength(500);

        RuleFor(v => v.PurchasePrice).GreaterThanOrEqualTo(0).WithMessage("Alış fiyatı negatif olamaz.");
        RuleFor(v => v.StorePrice).GreaterThanOrEqualTo(0).WithMessage("Mağaza satış fiyatı negatif olamaz.");
        RuleFor(v => v.WebPrice).GreaterThanOrEqualTo(0).WithMessage("Web satış fiyatı negatif olamaz.");

        RuleFor(v => v.PurchaseDiscountRate)
            .InclusiveBetween(0, 100)
            .WithMessage("Alış iskonto oranı 0 ile 100 arasında olmalı.");

        RuleFor(v => v.SalesDiscountRate)
            .InclusiveBetween(0, 100)
            .WithMessage("Satış iskonto oranı 0 ile 100 arasında olmalı.");

        RuleFor(v => v.PreferredSupplierId)
            .MustAsync(SupplierExists)
            .When(v => v.PreferredSupplierId is > 0)
            .WithMessage("Tedarikçi bulunamadı.");

        RuleFor(v => v.SupplierProductCode)
            .MaximumLength(64)
            .WithMessage("Tedarikçi ürün kodu 64 karakteri aşamaz.");

        RuleFor(v => v.Slug).MaximumLength(150);

        RuleFor(v => v.Color)
            .MaximumLength(32)
            .WithMessage("Renk 32 karakteri aşamaz.");

        RuleFor(v => v.Size)
            .MaximumLength(32)
            .WithMessage("Boyut 32 karakteri aşamaz.");

        RuleFor(v => v.ParentProductId)
            .MustAsync(ParentIsSellableRoot)
            .When(v => v.ParentProductId is > 0)
            .WithMessage("Ana ürün bulunamadı, kendisi varyant ya da bir set.");

        RuleFor(v => v)
            .Must(v => v.ParentProductId is > 0)
            .When(v => !string.IsNullOrWhiteSpace(v.Color) || !string.IsNullOrWhiteSpace(v.Size))
            .WithMessage("Renk veya boyut için ana ürün seçin.");

        RuleFor(v => v)
            .Must(v => !string.IsNullOrWhiteSpace(v.Color) || !string.IsNullOrWhiteSpace(v.Size))
            .When(v => v.ParentProductId is > 0)
            .WithMessage("Varyant için renk veya boyut girin.");

        RuleFor(v => v.IsBundle)
            .Equal(false)
            .When(v => v.CardType == StockCardType.Service)
            .WithMessage("Hizmet kartı set olamaz.");
        RuleFor(v => v.IsBundle)
            .Equal(false)
            .When(v => v.ParentProductId is > 0)
            .WithMessage("Varyant bir set olamaz.");

        RuleFor(v => v.Components)
            .NotNull()
            .WithMessage("Reçete listesi zorunludur.");

        RuleFor(v => v.Components)
            .NotEmpty()
            .When(v => v.IsBundle)
            .WithMessage("Set reçetesi en az bir kalem ister.");

        RuleFor(v => v.Components)
            .Must(items => items is { Count: 0 })
            .When(v => !v.IsBundle && v.Components is not null)
            .WithMessage("Set olmayan karta reçete bağlanamaz.");

        RuleFor(v => v.Components)
            .Must(items => items.Select(item => item.StockCardId).Distinct().Count() == items.Count)
            .When(v => v.IsBundle && v.Components is { Count: > 0 })
            .WithMessage("Reçetede aynı kalem iki kez duramaz.");

        RuleForEach(v => v.Components)
            .ChildRules(component =>
            {
                component.RuleFor(item => item.StockCardId)
                    .GreaterThan(0)
                    .WithMessage("Reçete kalemi seçin.");
                component.RuleFor(item => item.Quantity)
                    .GreaterThan(0)
                    .WithMessage("Reçete miktarı sıfırdan büyük olmalı.");
            })
            .When(v => v.Components is not null);

        RuleFor(v => v.OpeningQuantity)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Açılış miktarı negatif olamaz.");

        RuleFor(v => v.OpeningQuantity)
            .Equal(0)
            .When(v => !StockCardKinds.TracksStock(v.CardType) || v.IsBundle)
            .WithMessage("Hizmet kartı ve set ürün için açılış miktarı girilmez.");

        RuleFor(v => v.OpeningWarehouseId)
            .NotNull()
            .When(v => v.OpeningQuantity > 0)
            .WithMessage("Açılış miktarı için depo seçin.");

        RuleFor(v => v.OpeningWarehouseId)
            .MustAsync(WarehouseExists)
            .When(v => v.OpeningQuantity > 0 && v.OpeningWarehouseId.HasValue)
            .WithMessage("Depo bulunamadı.");

        RuleFor(v => v.Components)
            .MustAsync(ComponentsArePlainCards)
            .When(v => v.IsBundle && v.Components is { Count: > 0 })
            .WithMessage("Reçete kalemi bulunamadı veya kendisi bir set.");

        RuleFor(v => v.CardType)
            .IsInEnum()
            .WithMessage("Kart tipi zorunludur.");

        RuleFor(v => v.UnitCode)
            .NotEmpty()
            .WithMessage("Ölçü birimi zorunludur.")
            .MaximumLength(8);

        RuleFor(v => v.PurchaseVatRate)
            .InclusiveBetween(0, 100)
            .WithMessage("Alış KDV oranı 0 ile 100 arasında olmalı.");

        RuleFor(v => v.SalesVatRate)
            .InclusiveBetween(0, 100)
            .WithMessage("Satış KDV oranı 0 ile 100 arasında olmalı.");
    }

    private async Task<bool> WarehouseExists(int? warehouseId, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);

        return await _context.Warehouses.AnyAsync(
            warehouse => warehouse.Id == warehouseId && warehouse.CompanyId == companyId,
            cancellationToken);
    }

    private async Task<bool> CategoryExists(int categoryId, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);

        return await _context.StockCategories.AnyAsync(
            category => category.Id == categoryId && category.CompanyId == companyId,
            cancellationToken);
    }

    private static bool BarcodesAreDistinct(CreateStockCardCommand command)
    {
        var codes = new List<string>();
        if (!string.IsNullOrWhiteSpace(command.Barcode))
        {
            codes.Add(command.Barcode.Trim());
        }

        codes.AddRange(CreateStockCardCommandHandler.CleanBarcodes(command.ExtraBarcodes));
        return codes.Distinct(StringComparer.OrdinalIgnoreCase).Count() == codes.Count;
    }

    private async Task<bool> ExtraBarcodesAreFree(CreateStockCardCommand command, CancellationToken cancellationToken)
    {
        var codes = CreateStockCardCommandHandler.CleanBarcodes(command.ExtraBarcodes).ToList();
        if (codes.Count == 0)
        {
            return true;
        }

        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var onCard = await _context.StockCards.AnyAsync(
            card => card.CompanyId == companyId && card.Barcode != null && codes.Contains(card.Barcode),
            cancellationToken);
        var onExtra = await _context.StockCardBarcodes.AnyAsync(
            barcode => barcode.CompanyId == companyId && codes.Contains(barcode.Barcode),
            cancellationToken);
        return !onCard && !onExtra;
    }

    private async Task<bool> SupplierExists(int? supplierId, CancellationToken cancellationToken)
    {
        if (supplierId is not > 0)
        {
            return true;
        }

        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        return await _context.Suppliers.AnyAsync(
            supplier => supplier.Id == supplierId && supplier.CompanyId == companyId,
            cancellationToken);
    }

    private async Task<bool> BarcodeIsFree(string? barcode, CancellationToken cancellationToken)
    {
        var normalized = barcode?.Trim();
        if (string.IsNullOrEmpty(normalized))
        {
            return true;
        }

        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var onCard = await _context.StockCards.AnyAsync(
            card => card.CompanyId == companyId && card.Barcode == normalized,
            cancellationToken);
        var onExtra = await _context.StockCardBarcodes.AnyAsync(
            barcode => barcode.CompanyId == companyId && barcode.Barcode == normalized,
            cancellationToken);
        return !onCard && !onExtra;
    }

    private async Task<bool> ParentIsSellableRoot(int? parentId, CancellationToken cancellationToken)
    {
        if (parentId is not > 0)
        {
            return true;
        }

        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        return await _context.StockCards.AnyAsync(
            card => card.Id == parentId
                && card.CompanyId == companyId
                && card.ParentProductId == null
                && !card.IsBundle
                && card.IsActive,
            cancellationToken);
    }

    private async Task<bool> ComponentsArePlainCards(List<BundleComponentInput> components, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var ids = components.Select(item => item.StockCardId).ToList();
        var found = await _context.StockCards.CountAsync(
            card => ids.Contains(card.Id)
                && card.CompanyId == companyId
                && !card.IsBundle
                && card.IsActive,
            cancellationToken);
        return found == ids.Count;
    }
}
