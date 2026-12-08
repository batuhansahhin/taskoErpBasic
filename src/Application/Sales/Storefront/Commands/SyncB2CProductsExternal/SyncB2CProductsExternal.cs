using Tasko.Application.Common.Interfaces;
using Tasko.Application.Inventory.StockCards;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Storefront.Commands.SyncB2CProductsExternal;

public record SyncB2CProductsExternalCommand : IRequest<SyncB2CProductsExternalResult>
{
    public List<B2CExternalProductSyncItem> Items { get; init; } = [];
}

public class B2CExternalProductSyncItem
{
    public string? Sku { get; init; }

    public string? Barcode { get; init; }

    public decimal? B2CPrice { get; init; }

    public decimal? CompareAtPrice { get; init; }

    public bool? IsPublished { get; init; }

    public int? DisplayOrder { get; init; }

    public bool? IsFeatured { get; init; }

    public string? CustomTitle { get; init; }
}

public class SyncB2CProductsExternalResult
{
    public int UpdatedCount { get; init; }

    public IReadOnlyList<string> Errors { get; init; } = [];
}

public class SyncB2CProductsExternalCommandValidator : AbstractValidator<SyncB2CProductsExternalCommand>
{
    public SyncB2CProductsExternalCommandValidator()
    {
        RuleFor(command => command.Items).NotEmpty().WithMessage("En az bir ürün satırı gerekli.");
        RuleForEach(command => command.Items).ChildRules(item =>
        {
            item.RuleFor(row => row)
                .Must(row => !string.IsNullOrWhiteSpace(row.Sku) || !string.IsNullOrWhiteSpace(row.Barcode))
                .WithMessage("SKU veya barkod gerekli.");
            item.RuleFor(row => row.B2CPrice).GreaterThanOrEqualTo(0).When(row => row.B2CPrice.HasValue);
            item.RuleFor(row => row.DisplayOrder).GreaterThanOrEqualTo(0).When(row => row.DisplayOrder.HasValue);
        });
    }
}

public class SyncB2CProductsExternalCommandHandler : IRequestHandler<SyncB2CProductsExternalCommand, SyncB2CProductsExternalResult>
{
    private readonly IApplicationDbContext _context;

    public SyncB2CProductsExternalCommandHandler(IApplicationDbContext context) => _context = context;

    public async Task<SyncB2CProductsExternalResult> Handle(SyncB2CProductsExternalCommand request, CancellationToken cancellationToken)
    {
        var companyId = await _context.Companies.Select(company => company.Id).FirstAsync(cancellationToken);
        await B2CIsolatedStore.EnsureSeededAsync(_context, companyId, cancellationToken);

        var cards = await _context.StockCards
            .Where(card => card.CompanyId == companyId && card.IsActive)
            .ToListAsync(cancellationToken);
        var byCode = cards.ToDictionary(card => card.Code, StringComparer.OrdinalIgnoreCase);
        var byBarcode = cards
            .Where(card => !string.IsNullOrWhiteSpace(card.Barcode))
            .GroupBy(card => card.Barcode!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        var barcodes = await _context.StockCardBarcodes.AsNoTracking()
            .Where(item => cards.Select(card => card.Id).Contains(item.StockCardId))
            .ToListAsync(cancellationToken);
        foreach (var barcode in barcodes)
        {
            byBarcode.TryAdd(barcode.Barcode, cards.First(card => card.Id == barcode.StockCardId));
        }

        var cardIds = cards.Select(card => card.Id).ToList();
        var listings = await _context.B2CProductListings
            .Where(listing => cardIds.Contains(listing.ProductId))
            .ToListAsync(cancellationToken);
        var listingByProduct = listings.ToDictionary(listing => listing.ProductId);
        var prices = await _context.ProductChannelPrices
            .Where(price => price.CompanyId == companyId && cardIds.Contains(price.StockCardId) && price.Channel == SalesChannel.B2C)
            .ToListAsync(cancellationToken);

        var errors = new List<string>();
        var updated = 0;
        foreach (var item in request.Items)
        {
            StockCard? card = null;
            if (!string.IsNullOrWhiteSpace(item.Sku) && byCode.TryGetValue(item.Sku.Trim(), out var bySkuCard))
            {
                card = bySkuCard;
            }
            else if (!string.IsNullOrWhiteSpace(item.Barcode) && byBarcode.TryGetValue(item.Barcode.Trim(), out var byBarcodeCard))
            {
                card = byBarcodeCard;
            }

            if (card is null)
            {
                errors.Add($"Ürün bulunamadı: sku={item.Sku}; barcode={item.Barcode}");
                continue;
            }

            if (!listingByProduct.TryGetValue(card.Id, out var listing))
            {
                listing = await B2CIsolatedStore.GetOrCreateListingAsync(_context, card, prices, B2CIsolatedStore.SourceExternalApi, cancellationToken);
                listingByProduct[card.Id] = listing;
            }

            if (item.IsPublished is bool publish)
            {
                await StockCardStorefront.ApplyAsync(
                    _context, card, card.Slug, card.WebDescription, publish, card.IsPublishedOnB2B,
                    card.B2BWholesalePrice, card.B2BMinOrderQuantity, cancellationToken);
                listing.IsPublished = publish;
                if (!publish)
                {
                    listing.IsFeatured = false;
                }
            }

            if (item.B2CPrice is decimal priceValue)
            {
                listing.B2CPrice = priceValue;
            }

            if (item.CompareAtPrice is decimal compare)
            {
                listing.CompareAtPrice = compare;
            }

            if (item.DisplayOrder is int order)
            {
                listing.DisplayOrder = order;
            }

            if (item.IsFeatured is bool featured)
            {
                listing.IsFeatured = featured && listing.IsPublished;
            }

            if (item.CustomTitle is not null)
            {
                listing.CustomTitle = string.IsNullOrWhiteSpace(item.CustomTitle) ? null : item.CustomTitle.Trim();
            }

            if (!string.IsNullOrWhiteSpace(item.Sku))
            {
                listing.ExternalSku = item.Sku.Trim();
            }
            else if (!string.IsNullOrWhiteSpace(item.Barcode))
            {
                listing.ExternalSku = item.Barcode.Trim();
            }

            listing.SyncSource = B2CIsolatedStore.SourceExternalApi;
            listing.LastSyncedAt = DateTimeOffset.UtcNow;
            var channelPrice = prices.FirstOrDefault(price => price.StockCardId == card.Id);
            B2CIsolatedStore.MirrorListingToLegacy(card, listing, channelPrice, companyId, created =>
            {
                _context.ProductChannelPrices.Add(created);
                prices.Add(created);
            });
            updated++;
        }

        await _context.SaveChangesAsync(cancellationToken);
        await B2CIsolatedStore.WriteLogAsync(
            _context,
            companyId,
            B2CIsolatedStore.SourceExternalApi,
            "SyncProducts",
            updated,
            errors.Count == 0,
            errors.Count == 0 ? $"Updated={updated}" : string.Join("; ", errors.Take(20)),
            cancellationToken);

        if (updated == 0 && errors.Count > 0)
        {
            throw new ValidationException(errors.Select(message => new ValidationFailure("items", message)).ToList());
        }

        return new SyncB2CProductsExternalResult { UpdatedCount = updated, Errors = errors };
    }
}
