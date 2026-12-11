using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Inventory.StockCards.Commands.CreateStockCard;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Inventory;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Inventory.StockCards.Commands.UpdateStockCard;

[Authorize(Roles = RoleSets.InventoryWrite)]
public record UpdateStockCardCommand : IRequest
{
    public int StockCardId { get; init; }

    /// <summary>Yeni kategori; boşsa kategori değişmez. Stok kodu kategori değişse de korunur (belge ve entegrasyonlar koda bağlıdır).</summary>
    public int? CategoryId { get; init; }

    public string Name { get; init; } = string.Empty;

    public string? Barcode { get; init; }

    public List<string> ExtraBarcodes { get; init; } = [];

    public int? ParentProductId { get; init; }

    public string? Color { get; init; }

    public string? Size { get; init; }

    public bool IsBundle { get; init; }

    public List<BundleComponentInput> Components { get; init; } = [];

    public StockCardType CardType { get; init; }

    public string UnitCode { get; init; } = string.Empty;

    public bool CanPurchase { get; init; }

    public bool CanSell { get; init; }

    public decimal PurchaseVatRate { get; init; }

    public decimal SalesVatRate { get; init; }

    public decimal CriticalStockLevel { get; init; } = 3m;

    public decimal? MaxStockLevel { get; init; }

    public string? Description { get; init; }

    public decimal PurchasePrice { get; init; }

    public decimal StorePrice { get; init; }

    public decimal WebPrice { get; init; }

    public decimal PurchaseDiscountRate { get; init; }

    public decimal SalesDiscountRate { get; init; }

    public int? PreferredSupplierId { get; init; }

    public string? SupplierProductCode { get; init; }

    public bool IsActive { get; init; } = true;

    public string? Slug { get; init; }

    public string? WebDescription { get; init; }

    public bool IsPublishedOnB2C { get; init; }

}

public class UpdateStockCardCommandValidator : AbstractValidator<UpdateStockCardCommand>
{
    private readonly IApplicationDbContext _context;

    public UpdateStockCardCommandValidator(IApplicationDbContext context)
    {
        _context = context;
        RuleFor(v => v.StockCardId).GreaterThan(0);
        RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Barcode).MaximumLength(32);
        RuleFor(v => v.ExtraBarcodes).Must(items => items is null || items.All(item => item is null || item.Trim().Length <= 32));
        RuleFor(v => v).Must(BarcodesAreDistinct).WithMessage("Ana barkod ve ek barkodlar birbirinden farklı olmalı.");
        RuleFor(v => v).MustAsync(BarcodesAreFree).WithMessage("Barkod başka bir stok kartında duruyor.");
        RuleFor(v => v.Color).MaximumLength(32);
        RuleFor(v => v.Size).MaximumLength(32);
        RuleFor(v => v).Must(v => v.ParentProductId is > 0)
            .When(v => !string.IsNullOrWhiteSpace(v.Color) || !string.IsNullOrWhiteSpace(v.Size))
            .WithMessage("Renk veya boyut için ana ürün seçin.");
        RuleFor(v => v).Must(v => !string.IsNullOrWhiteSpace(v.Color) || !string.IsNullOrWhiteSpace(v.Size))
            .When(v => v.ParentProductId is > 0)
            .WithMessage("Varyant için renk veya boyut girin.");
        RuleFor(v => v.IsBundle).Equal(false).When(v => v.ParentProductId is > 0).WithMessage("Varyant bir set olamaz.");
        RuleFor(v => v.Components).NotEmpty().When(v => v.IsBundle).WithMessage("Set reçetesi en az bir kalem ister.");
        RuleFor(v => v.Components).Must(items => items is null || items.Count == 0).When(v => !v.IsBundle)
            .WithMessage("Set olmayan karta reçete bağlanamaz.");
        RuleFor(v => v.UnitCode).NotEmpty().MaximumLength(8);
        RuleFor(v => v.CriticalStockLevel).GreaterThanOrEqualTo(0);
        RuleFor(v => v.MaxStockLevel).GreaterThanOrEqualTo(0).When(v => v.MaxStockLevel.HasValue);
        RuleFor(v => v.Description).MaximumLength(500);
        RuleFor(v => v.PurchasePrice).GreaterThanOrEqualTo(0).WithMessage("Alış fiyatı negatif olamaz.");
        RuleFor(v => v.StorePrice).GreaterThanOrEqualTo(0).WithMessage("Mağaza satış fiyatı negatif olamaz.");
        RuleFor(v => v.WebPrice).GreaterThanOrEqualTo(0).WithMessage("Web satış fiyatı negatif olamaz.");
        RuleFor(v => v.PurchaseDiscountRate).InclusiveBetween(0, 100);
        RuleFor(v => v.SalesDiscountRate).InclusiveBetween(0, 100);
        RuleFor(v => v.SupplierProductCode).MaximumLength(64);
        RuleFor(v => v.Slug).MaximumLength(150);
        RuleFor(v => v.IsBundle)
            .Equal(false)
            .When(v => v.CardType == StockCardType.Service)
            .WithMessage("Hizmet kartı set olamaz.");
        RuleFor(v => v.SalesVatRate).Must(rate => rate is 1m or 10m or 20m).WithMessage("KDV %1, %10 veya %20 olabilir.");
        RuleFor(v => v.ParentProductId).MustAsync(ParentIsSellableRoot).When(v => v.ParentProductId is > 0)
            .WithMessage("Ana ürün bulunamadı, kendisi varyant ya da bir set.");
        RuleFor(v => v.PreferredSupplierId).MustAsync(SupplierExists).When(v => v.PreferredSupplierId is > 0)
            .WithMessage("Tedarikçi bulunamadı.");
        RuleFor(v => v.CategoryId).MustAsync(CategoryExists).When(v => v.CategoryId is > 0)
            .WithMessage("Kategori bulunamadı.");
    }

    private async Task<bool> CategoryExists(int? categoryId, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        return await _context.StockCategories.AnyAsync(
            category => category.Id == categoryId && category.CompanyId == companyId,
            cancellationToken);
    }

    private static bool BarcodesAreDistinct(UpdateStockCardCommand command)
    {
        var codes = new List<string>();
        if (!string.IsNullOrWhiteSpace(command.Barcode))
        {
            codes.Add(command.Barcode.Trim());
        }

        codes.AddRange(CreateStockCardCommandHandler.CleanBarcodes(command.ExtraBarcodes));
        return codes.Distinct(StringComparer.OrdinalIgnoreCase).Count() == codes.Count;
    }

    private async Task<bool> BarcodesAreFree(UpdateStockCardCommand command, CancellationToken cancellationToken)
    {
        var codes = new List<string>();
        if (!string.IsNullOrWhiteSpace(command.Barcode))
        {
            codes.Add(command.Barcode.Trim());
        }

        codes.AddRange(CreateStockCardCommandHandler.CleanBarcodes(command.ExtraBarcodes));
        if (codes.Count == 0)
        {
            return true;
        }

        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var onCard = await _context.StockCards.AnyAsync(
            card => card.CompanyId == companyId
                && card.Id != command.StockCardId
                && card.Barcode != null
                && codes.Contains(card.Barcode),
            cancellationToken);
        var onExtra = await _context.StockCardBarcodes.AnyAsync(
            barcode => barcode.CompanyId == companyId
                && barcode.StockCardId != command.StockCardId
                && codes.Contains(barcode.Barcode),
            cancellationToken);
        return !onCard && !onExtra;
    }

    private async Task<bool> ParentIsSellableRoot(UpdateStockCardCommand command, int? parentId, CancellationToken cancellationToken)
    {
        if (parentId is not > 0 || parentId == command.StockCardId)
        {
            return parentId != command.StockCardId;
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
}

public class UpdateStockCardCommandHandler : IRequestHandler<UpdateStockCardCommand>
{
    private readonly IApplicationDbContext _context;

    public UpdateStockCardCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(UpdateStockCardCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var card = await _context.StockCards.SingleOrDefaultAsync(
            item => item.Id == request.StockCardId && item.CompanyId == companyId,
            cancellationToken);
        Guard.Against.NotFound(request.StockCardId, card);

        var hasMovement = await _context.StockDocumentLines.AnyAsync(line => line.StockCardId == card.Id, cancellationToken);
        if (hasMovement && request.CardType != card.CardType)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.CardType), "Hareket görmüş kartın tipi değiştirilemez. Bağlı belgeler silinince kilit açılır.")]);
        }

        if (request.CategoryId is > 0)
        {
            card.CategoryId = request.CategoryId.Value;
        }

        card.Name = request.Name.Trim();
        card.Barcode = string.IsNullOrWhiteSpace(request.Barcode) ? null : request.Barcode.Trim();
        card.ParentProductId = request.ParentProductId is > 0 ? request.ParentProductId : null;
        card.Color = string.IsNullOrWhiteSpace(request.Color) ? null : request.Color.Trim();
        card.Size = string.IsNullOrWhiteSpace(request.Size) ? null : request.Size.Trim();
        card.IsBundle = request.IsBundle;
        card.CardType = request.CardType;
        card.UnitCode = request.UnitCode.Trim().ToUpperInvariant();
        card.CanPurchase = request.CanPurchase;
        card.CanSell = request.CanSell;
        card.PurchaseVatRate = request.PurchaseVatRate;
        card.SalesVatRate = request.SalesVatRate;
        var tracksStock = StockCardKinds.TracksStock(request.CardType);
        card.CriticalStockLevel = tracksStock ? request.CriticalStockLevel : 0m;
        card.MaxStockLevel = tracksStock ? request.MaxStockLevel : null;
        card.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        card.PurchasePrice = request.PurchasePrice;
        card.StorePrice = request.StorePrice;
        card.WebPrice = request.WebPrice;
        card.PurchaseDiscountRate = request.PurchaseDiscountRate;
        card.SalesDiscountRate = request.SalesDiscountRate;
        card.PreferredSupplierId = request.PreferredSupplierId is > 0 ? request.PreferredSupplierId : null;
        card.SupplierProductCode = string.IsNullOrWhiteSpace(request.SupplierProductCode) ? null : request.SupplierProductCode.Trim();
        card.IsActive = request.IsActive;
        await StockCardStorefront.ApplyAsync(
            _context,
            card,
            request.Slug,
            request.WebDescription,
            request.IsPublishedOnB2C,
            cancellationToken);

        await _context.ExecuteInTransactionAsync(async ct =>
        {
            var barcodes = await _context.StockCardBarcodes.Where(item => item.StockCardId == card.Id).ToListAsync(ct);
            _context.StockCardBarcodes.RemoveRange(barcodes);
            foreach (var barcode in CreateStockCardCommandHandler.CleanBarcodes(request.ExtraBarcodes))
            {
                _context.StockCardBarcodes.Add(new StockCardBarcode
                {
                    CompanyId = companyId,
                    StockCardId = card.Id,
                    Barcode = barcode
                });
            }

            var recipe = await _context.ProductBundleItems.Where(item => item.BundleStockCardId == card.Id).ToListAsync(ct);
            _context.ProductBundleItems.RemoveRange(recipe);
            if (request.IsBundle)
            {
                foreach (var component in request.Components)
                {
                    _context.ProductBundleItems.Add(ProductBundleItem.Create(
                        companyId,
                        card.Id,
                        component.StockCardId,
                        component.Quantity));
                }
            }

            await _context.SaveChangesAsync(ct);
        }, cancellationToken);
    }
}
