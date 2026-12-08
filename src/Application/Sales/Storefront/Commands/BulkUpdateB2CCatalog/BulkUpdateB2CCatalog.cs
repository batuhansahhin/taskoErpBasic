using System.Text.Json.Serialization;
using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Inventory.StockCards;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Storefront.Commands.BulkUpdateB2CCatalog;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum B2CCatalogBulkAction
{
    Publish = 1,
    Unpublish = 2,
    SetCategory = 3,
    SetFeatured = 4,
    UnsetFeatured = 5,
    UpdatePrice = 6,
    AutoOrder = 7
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum B2CCatalogPriceMode
{
    CopyStorePrice = 1,
    PercentageAdjust = 2,
    FixedPrice = 3
}

[Authorize(Roles = RoleSets.Channels)]
public record BulkUpdateB2CCatalogCommand : IRequest<BulkUpdateB2CCatalogResult>
{
    public B2CCatalogBulkAction Action { get; init; }

    public List<int> StockCardIds { get; init; } = [];

    public int? CategoryId { get; init; }

    public B2CCatalogPriceMode? PriceMode { get; init; }

    public decimal? Percentage { get; init; }

    public decimal? FixedPrice { get; init; }

    public int AutoOrderStart { get; init; } = 10;

    public int AutoOrderStep { get; init; } = 10;
}

public class BulkUpdateB2CCatalogResult
{
    public int UpdatedCount { get; init; }
}

public class BulkUpdateB2CCatalogCommandValidator : AbstractValidator<BulkUpdateB2CCatalogCommand>
{
    public BulkUpdateB2CCatalogCommandValidator()
    {
        RuleFor(command => command.Action).IsInEnum();
        RuleFor(command => command.StockCardIds).NotEmpty().WithMessage("En az bir ürün seçin.");
        RuleFor(command => command.CategoryId)
            .GreaterThan(0)
            .When(command => command.Action == B2CCatalogBulkAction.SetCategory)
            .WithMessage("Kategori seçin.");
        RuleFor(command => command.PriceMode)
            .NotNull()
            .IsInEnum()
            .When(command => command.Action == B2CCatalogBulkAction.UpdatePrice)
            .WithMessage("Fiyat modu seçin.");
        RuleFor(command => command.FixedPrice)
            .GreaterThanOrEqualTo(0)
            .When(command => command.Action == B2CCatalogBulkAction.UpdatePrice
                && command.PriceMode == B2CCatalogPriceMode.FixedPrice)
            .WithMessage("Sabit fiyat negatif olamaz.");
        RuleFor(command => command.AutoOrderStep)
            .GreaterThan(0)
            .When(command => command.Action == B2CCatalogBulkAction.AutoOrder);
    }
}

public class BulkUpdateB2CCatalogCommandHandler : IRequestHandler<BulkUpdateB2CCatalogCommand, BulkUpdateB2CCatalogResult>
{
    private readonly IApplicationDbContext _context;

    public BulkUpdateB2CCatalogCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<BulkUpdateB2CCatalogResult> Handle(BulkUpdateB2CCatalogCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        await B2CIsolatedStore.EnsureSeededAsync(_context, companyId, cancellationToken);

        var ids = request.StockCardIds.Distinct().ToList();
        var cards = await _context.StockCards
            .Where(card => card.CompanyId == companyId && ids.Contains(card.Id) && card.IsActive && card.CanSell)
            .OrderBy(card => card.Code)
            .ToListAsync(cancellationToken);
        if (cards.Count != ids.Count)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.StockCardIds), "Bazı ürünler bulunamadı.")]);
        }

        StockCategory? category = null;
        if (request.Action == B2CCatalogBulkAction.SetCategory)
        {
            category = await _context.StockCategories
                .SingleOrDefaultAsync(item => item.Id == request.CategoryId && item.CompanyId == companyId, cancellationToken);
            Guard.Against.NotFound(request.CategoryId!.Value, category);
        }

        var listings = await _context.B2CProductListings
            .Where(listing => ids.Contains(listing.ProductId))
            .ToListAsync(cancellationToken);
        var listingByProduct = listings.ToDictionary(listing => listing.ProductId);
        var prices = await _context.ProductChannelPrices
            .Where(price => price.CompanyId == companyId
                && ids.Contains(price.StockCardId)
                && (price.Channel == SalesChannel.B2C || price.Channel == SalesChannel.Store))
            .ToListAsync(cancellationToken);

        var orderedCards = cards
            .OrderBy(card => listingByProduct.TryGetValue(card.Id, out var listing) ? listing.DisplayOrder : card.B2CDisplayOrder)
            .ThenBy(card => card.Code)
            .ToList();

        var order = request.AutoOrderStart;
        foreach (var card in orderedCards)
        {
            if (!listingByProduct.TryGetValue(card.Id, out var listing))
            {
                listing = await B2CIsolatedStore.GetOrCreateListingAsync(_context, card, prices, B2CIsolatedStore.SourcePanel, cancellationToken);
                listingByProduct[card.Id] = listing;
            }

            switch (request.Action)
            {
                case B2CCatalogBulkAction.Publish:
                    await StockCardStorefront.ApplyAsync(
                        _context, card, card.Slug, card.WebDescription, true, card.IsPublishedOnB2B,
                        card.B2BWholesalePrice, card.B2BMinOrderQuantity, cancellationToken);
                    listing.IsPublished = true;
                    break;
                case B2CCatalogBulkAction.Unpublish:
                    await StockCardStorefront.ApplyAsync(
                        _context, card, card.Slug, card.WebDescription, false, card.IsPublishedOnB2B,
                        card.B2BWholesalePrice, card.B2BMinOrderQuantity, cancellationToken);
                    listing.IsPublished = false;
                    listing.IsFeatured = false;
                    break;
                case B2CCatalogBulkAction.SetCategory:
                    card.CategoryId = category!.Id;
                    break;
                case B2CCatalogBulkAction.SetFeatured:
                    if (!listing.IsPublished)
                    {
                        await StockCardStorefront.ApplyAsync(
                            _context, card, card.Slug, card.WebDescription, true, card.IsPublishedOnB2B,
                            card.B2BWholesalePrice, card.B2BMinOrderQuantity, cancellationToken);
                        listing.IsPublished = true;
                    }

                    listing.IsFeatured = true;
                    break;
                case B2CCatalogBulkAction.UnsetFeatured:
                    listing.IsFeatured = false;
                    break;
                case B2CCatalogBulkAction.UpdatePrice:
                    ApplyPrice(card, listing, prices, companyId, request);
                    break;
                case B2CCatalogBulkAction.AutoOrder:
                    listing.DisplayOrder = order;
                    order += request.AutoOrderStep;
                    break;
            }

            listing.SyncSource = B2CIsolatedStore.SourcePanel;
            listing.LastSyncedAt = DateTimeOffset.UtcNow;
            var b2cPrice = prices.FirstOrDefault(price => price.StockCardId == card.Id && price.Channel == SalesChannel.B2C);
            B2CIsolatedStore.MirrorListingToLegacy(card, listing, b2cPrice, companyId, created =>
            {
                _context.ProductChannelPrices.Add(created);
                prices.Add(created);
            });
        }

        await _context.SaveChangesAsync(cancellationToken);
        await B2CIsolatedStore.WriteLogAsync(
            _context, companyId, B2CIsolatedStore.SourcePanel, $"Bulk{request.Action}", orderedCards.Count, true,
            $"Ids={string.Join(',', orderedCards.Select(card => card.Id))}", cancellationToken);
        return new BulkUpdateB2CCatalogResult { UpdatedCount = orderedCards.Count };
    }

    private void ApplyPrice(
        StockCard card,
        B2CProductListing listing,
        List<ProductChannelPrice> prices,
        int companyId,
        BulkUpdateB2CCatalogCommand request)
    {
        var store = prices.FirstOrDefault(price => price.StockCardId == card.Id && price.Channel == SalesChannel.Store && price.IsActive);
        var next = request.PriceMode switch
        {
            B2CCatalogPriceMode.CopyStorePrice => store?.SalePrice ?? 0m,
            B2CCatalogPriceMode.PercentageAdjust => RoundMoney((store?.SalePrice ?? listing.B2CPrice) * (1m + (request.Percentage ?? 0m) / 100m)),
            B2CCatalogPriceMode.FixedPrice => request.FixedPrice ?? 0m,
            _ => listing.B2CPrice
        };

        if (next < 0)
        {
            next = 0m;
        }

        listing.B2CPrice = next;
        if (store is not null && store.SalePrice > next && next > 0)
        {
            listing.CompareAtPrice = store.SalePrice;
        }
    }

    private static decimal RoundMoney(decimal value)
        => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
