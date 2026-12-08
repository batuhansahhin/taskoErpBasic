using Tasko.Application.Common.Interfaces;
using Tasko.Application.Sales.Storefront;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Inventory;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Inventory.StockCards;

internal static class StockCardStorefront
{
    public static async Task ApplyAsync(
        IApplicationDbContext context,
        StockCard card,
        string? slug,
        string? webDescription,
        bool publishOnB2C,
        bool publishOnB2B,
        decimal wholesalePrice,
        int minOrderQuantity,
        CancellationToken cancellationToken)
    {
        var seed = ProductSlugs.FromText(slug) ?? ProductSlugs.FromText(card.Name);
        if (publishOnB2C && seed is null)
        {
            throw new ValidationException([new ValidationFailure(nameof(slug), "Vitrin adresi üretilemedi.")]);
        }

        card.Slug = seed is null ? null : await UniqueSlugAsync(context, card.CompanyId, card.Id, seed, cancellationToken);
        card.WebDescription = string.IsNullOrWhiteSpace(webDescription) ? null : webDescription.Trim();
        card.IsPublishedOnB2C = publishOnB2C;
        card.IsPublishedOnB2B = publishOnB2B;
        card.B2BWholesalePrice = wholesalePrice < 0 ? 0 : wholesalePrice;
        card.B2BMinOrderQuantity = minOrderQuantity < 1 ? 1 : minOrderQuantity;

        if (publishOnB2C || await context.B2CProductListings.AnyAsync(item => item.ProductId == card.Id, cancellationToken))
        {
            var prices = await context.ProductChannelPrices
                .Where(price => price.StockCardId == card.Id
                    && (price.Channel == SalesChannel.B2C || price.Channel == SalesChannel.Store)
                    && price.IsActive)
                .ToListAsync(cancellationToken);
            var listing = await B2CIsolatedStore.GetOrCreateListingAsync(
                context,
                card,
                prices,
                B2CIsolatedStore.SourcePanel,
                cancellationToken);
            listing.IsPublished = publishOnB2C;
            listing.LastSyncedAt = DateTimeOffset.UtcNow;
            listing.SyncSource = B2CIsolatedStore.SourcePanel;
        }
    }

    private static async Task<string> UniqueSlugAsync(
        IApplicationDbContext context,
        int companyId,
        int cardId,
        string seed,
        CancellationToken cancellationToken)
    {
        var candidate = seed;
        var suffix = 2;
        while (await context.StockCards.AnyAsync(
            item => item.CompanyId == companyId && item.Id != cardId && item.Slug == candidate,
            cancellationToken))
        {
            var tail = "-" + suffix++;
            var stem = seed.Length + tail.Length > 150 ? seed[..(150 - tail.Length)].Trim('-') : seed;
            candidate = stem + tail;
        }

        return candidate;
    }
}
