using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Inventory.StockEntries;
using Tasko.Application.Sales.Storefront;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Exceptions;
using Tasko.Domain.Inventory;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Inventory.StockCards.Commands.CreateStockCard;

[Authorize(Roles = RoleSets.InventoryWrite)]
public record CreateStockCardCommand : IRequest<int>
{
    public int CategoryId { get; init; }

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

    public string? Slug { get; init; }

    public string? WebDescription { get; init; }

    public bool IsPublishedOnB2C { get; init; }

    /// <summary>Açılış stoğunun gireceği depo; açılış miktarı varsa zorunludur.</summary>
    public int? OpeningWarehouseId { get; init; }

    /// <summary>Kart açılırken depoya girecek miktar. 0'dan büyükse kartla aynı işlemde Devir Girişi fişi işlenir; birim maliyet alış fiyatıdır.</summary>
    public decimal OpeningQuantity { get; init; }
}

public record BundleComponentInput
{
    public int StockCardId { get; init; }

    public decimal Quantity { get; init; }
}

public class CreateStockCardCommandHandler : IRequestHandler<CreateStockCardCommand, int>
{
    private readonly IApplicationDbContext _context;
    private readonly IStockPostingService _stockPosting;

    public CreateStockCardCommandHandler(IApplicationDbContext context, IStockPostingService stockPosting)
    {
        _context = context;
        _stockPosting = stockPosting;
    }

    public async Task<int> Handle(CreateStockCardCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var category = await _context.StockCategories
            .SingleOrDefaultAsync(item => item.Id == request.CategoryId && item.CompanyId == companyId, cancellationToken);

        Guard.Against.NotFound(request.CategoryId, category);

        var card = new StockCard
        {
            CompanyId = companyId,
            CategoryId = category.Id,
            Name = request.Name.Trim(),
            Barcode = BlankToNull(request.Barcode),
            ParentProductId = request.ParentProductId is > 0 ? request.ParentProductId : null,
            Color = BlankToNull(request.Color),
            Size = BlankToNull(request.Size),
            IsBundle = request.IsBundle,
            CardType = request.CardType,
            UnitCode = request.UnitCode.Trim().ToUpperInvariant(),
            CanPurchase = request.CanPurchase,
            CanSell = request.CanSell,
            PurchaseVatRate = request.PurchaseVatRate,
            SalesVatRate = request.SalesVatRate,
            CriticalStockLevel = StockCardKinds.TracksStock(request.CardType) ? request.CriticalStockLevel : 0m,
            MaxStockLevel = StockCardKinds.TracksStock(request.CardType) ? request.MaxStockLevel : null,
            Description = BlankToNull(request.Description),
            PurchasePrice = request.PurchasePrice,
            StorePrice = request.StorePrice,
            WebPrice = request.WebPrice,
            PurchaseDiscountRate = request.PurchaseDiscountRate,
            SalesDiscountRate = request.SalesDiscountRate,
            PreferredSupplierId = request.PreferredSupplierId is > 0 ? request.PreferredSupplierId : null,
            SupplierProductCode = BlankToNull(request.SupplierProductCode),
            IsActive = true
        };
        await StockCardStorefront.ApplyAsync(
            _context,
            card,
            request.Slug,
            request.WebDescription,
            request.IsPublishedOnB2C,
            cancellationToken);

        await _context.ExecuteInTransactionAsync(async ct =>
        {
            card.Code = await StockCardNumbers.NextAsync(_context, companyId, category.Code, ct);
            _context.StockCards.Add(card);
            await _context.SaveChangesAsync(ct);

            foreach (var barcode in CleanBarcodes(request.ExtraBarcodes))
            {
                _context.StockCardBarcodes.Add(new StockCardBarcode
                {
                    CompanyId = companyId,
                    StockCardId = card.Id,
                    Barcode = barcode
                });
            }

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

                await _context.SaveChangesAsync(ct);
            }

            var config = await B2CIsolatedStore.GetOrCreateConfigAsync(_context, companyId, ct);
            if (config.AutoCreateListingForNewProducts || request.IsPublishedOnB2C)
            {
                await B2CIsolatedStore.GetOrCreateListingAsync(
                    _context, card, B2CIsolatedStore.SourceSyncJob, ct);
                await _context.SaveChangesAsync(ct);
            }

            if (request.OpeningQuantity > 0 && request.OpeningWarehouseId is int warehouseId)
            {
                await PostOpeningStockAsync(companyId, card, warehouseId, request.OpeningQuantity, ct);
            }
        }, cancellationToken);

        return card.Id;
    }

    /// <summary>Açılış miktarını Devir Girişi fişiyle depoya işler; ayrı tablo açılmaz, cari satırı yazılmaz.</summary>
    private async Task PostOpeningStockAsync(int companyId, StockCard card, int warehouseId, decimal quantity, CancellationToken ct)
    {
        var documentNo = await DocumentNumbers.NextAsync(_context, companyId, StockDocumentType.OpeningEntry, ct);
        var document = StockDocument.CreateDraft(
            companyId,
            StockDocumentType.OpeningEntry,
            documentNo,
            DateOnly.FromDateTime(DateTime.Today),
            warehouseId,
            "Stok kartı açılış miktarı");
        document.AddLine(card.Id, quantity, card.PurchasePrice);
        _context.StockDocuments.Add(document);
        await _context.SaveChangesAsync(ct);

        try
        {
            await _stockPosting.PostAsync(document, ct);
            await _context.SaveChangesAsync(ct);
        }
        catch (DocumentPostingException ex)
        {
            throw new ValidationException([new ValidationFailure(nameof(CreateStockCardCommand.OpeningQuantity), ex.Message)]);
        }
    }

    private static string? BlankToNull(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    internal static IEnumerable<string> CleanBarcodes(IEnumerable<string>? barcodes)
    {
        return (barcodes ?? []).Select(item => item.Trim()).Where(item => item.Length > 0);
    }
}
