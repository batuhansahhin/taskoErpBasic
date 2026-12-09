using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Entities;

namespace Tasko.Application.Sales.Storefront;

public static class B2CIsolatedStore
{
    public const string SourcePanel = "Panel";
    public const string SourceExcel = "Excel";
    public const string SourceExternalApi = "ExternalApi";
    public const string SourceSyncJob = "SyncJob";

    public static async Task EnsureSeededAsync(IApplicationDbContext context, int companyId, CancellationToken cancellationToken)
    {
        var existingListingIds = await context.B2CProductListings
            .Select(listing => listing.ProductId)
            .ToListAsync(cancellationToken);
        var listingSet = existingListingIds.ToHashSet();
        var cards = await context.StockCards
            .Where(card => card.CompanyId == companyId)
            .ToListAsync(cancellationToken);
        var missingCards = cards.Where(card => !listingSet.Contains(card.Id)).ToList();
        if (missingCards.Count > 0)
        {
            foreach (var card in missingCards)
            {
                context.B2CProductListings.Add(new B2CProductListing
                {
                    ProductId = card.Id,
                    ExternalSku = card.Barcode ?? card.Code,
                    IsPublished = card.IsPublishedOnB2C,
                    B2CPrice = card.WebPrice,
                    CompareAtPrice = StorefrontCatalog.CompareAtPrice(card),
                    IsFeatured = card.IsFeaturedOnB2C,
                    DisplayOrder = card.B2CDisplayOrder,
                    SyncSource = SourceSyncJob,
                    LastSyncedAt = DateTimeOffset.UtcNow
                });
            }
        }

        var existingCategoryIds = await context.B2CCategorySettings
            .Select(setting => setting.CategoryId)
            .ToListAsync(cancellationToken);
        var categorySet = existingCategoryIds.ToHashSet();
        var missingCategories = await context.StockCategories
            .Where(category => category.CompanyId == companyId)
            .ToListAsync(cancellationToken);
        missingCategories = missingCategories.Where(category => !categorySet.Contains(category.Id)).ToList();
        foreach (var category in missingCategories)
        {
            context.B2CCategorySettings.Add(new B2CCategorySetting
            {
                CategoryId = category.Id,
                IsVisibleOnB2C = category.IsVisibleOnB2C,
                B2CDisplayName = category.CollectionBadge,
                MenuOrder = category.B2CMenuOrder,
                ShowAsCollectionBubble = !string.IsNullOrWhiteSpace(category.CollectionBadge)
            });
        }

        var configMissing = !await context.B2CIntegrationConfigs.AnyAsync(item => item.CompanyId == companyId, cancellationToken);
        if (configMissing)
        {
            var company = await context.Companies.AsNoTracking()
                .SingleOrDefaultAsync(item => item.Id == companyId, cancellationToken);
            context.B2CIntegrationConfigs.Add(new B2CIntegrationConfig
            {
                CompanyId = companyId,
                IsStorefrontActive = true,
                AutoSyncNewProducts = true,
                SyncIntervalMinutes = 60,
                HideUncategorizedProducts = company?.HideUncategorizedProducts ?? true,
                SafetyStockBuffer = company?.SafetyStockBuffer ?? 0,
                UseStorePriceWhenB2CPriceZero = true,
                AllowCustomerCancelBeforeShipment = true,
                UpdatedAt = DateTimeOffset.UtcNow
            });
        }

        if (missingCards.Count > 0 || missingCategories.Count > 0 || configMissing)
        {
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    public static async Task<B2CProductListing> GetOrCreateListingAsync(
        IApplicationDbContext context,
        StockCard card,
        string syncSource,
        CancellationToken cancellationToken)
    {
        var listing = await context.B2CProductListings
            .SingleOrDefaultAsync(item => item.ProductId == card.Id, cancellationToken);
        if (listing is not null)
        {
            return listing;
        }

        listing = new B2CProductListing
        {
            ProductId = card.Id,
            ExternalSku = card.Barcode ?? card.Code,
            IsPublished = card.IsPublishedOnB2C,
            B2CPrice = card.WebPrice,
            IsFeatured = card.IsFeaturedOnB2C,
            DisplayOrder = card.B2CDisplayOrder,
            SyncSource = syncSource,
            LastSyncedAt = DateTimeOffset.UtcNow
        };
        context.B2CProductListings.Add(listing);
        return listing;
    }

    public static async Task<B2CCategorySetting> GetOrCreateCategorySettingAsync(
        IApplicationDbContext context,
        StockCategory category,
        CancellationToken cancellationToken)
    {
        var setting = await context.B2CCategorySettings
            .SingleOrDefaultAsync(item => item.CategoryId == category.Id, cancellationToken);
        if (setting is not null)
        {
            return setting;
        }

        setting = new B2CCategorySetting
        {
            CategoryId = category.Id,
            IsVisibleOnB2C = category.IsVisibleOnB2C,
            B2CDisplayName = category.CollectionBadge,
            MenuOrder = category.B2CMenuOrder,
            ShowAsCollectionBubble = !string.IsNullOrWhiteSpace(category.CollectionBadge)
        };
        context.B2CCategorySettings.Add(setting);
        return setting;
    }

    public static async Task<B2CIntegrationConfig> GetOrCreateConfigAsync(
        IApplicationDbContext context,
        int companyId,
        CancellationToken cancellationToken)
    {
        var config = await context.B2CIntegrationConfigs
            .SingleOrDefaultAsync(item => item.CompanyId == companyId, cancellationToken);
        if (config is not null)
        {
            return config;
        }

        var company = await context.Companies.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == companyId, cancellationToken);
        config = new B2CIntegrationConfig
        {
            CompanyId = companyId,
            IsStorefrontActive = true,
            AutoSyncNewProducts = true,
            SyncIntervalMinutes = 60,
            HideUncategorizedProducts = company?.HideUncategorizedProducts ?? true,
            SafetyStockBuffer = company?.SafetyStockBuffer ?? 0,
            UseStorePriceWhenB2CPriceZero = true,
            AllowCustomerCancelBeforeShipment = true,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        context.B2CIntegrationConfigs.Add(config);
        await context.SaveChangesAsync(cancellationToken);
        return config;
    }

    /// <summary>Vitrin listesindeki yayın, sıra ve fiyatı stok kartına yazar; web fiyatının kaynağı karttır.</summary>
    public static void MirrorListingToCard(StockCard card, B2CProductListing listing)
    {
        card.IsPublishedOnB2C = listing.IsPublished;
        card.IsFeaturedOnB2C = listing.IsPublished && listing.IsFeatured;
        card.B2CDisplayOrder = listing.DisplayOrder;
        card.WebPrice = listing.B2CPrice < 0 ? 0m : listing.B2CPrice;
    }

    public static void MirrorCategoryToLegacy(StockCategory category, B2CCategorySetting setting)
    {
        category.IsVisibleOnB2C = setting.IsVisibleOnB2C;
        category.B2CMenuOrder = setting.MenuOrder;
        category.CollectionBadge = setting.ShowAsCollectionBubble
            ? (string.IsNullOrWhiteSpace(setting.B2CDisplayName) ? "Koleksiyon" : setting.B2CDisplayName.Trim())
            : null;
    }

    public static async Task WriteLogAsync(
        IApplicationDbContext context,
        int companyId,
        string source,
        string operation,
        int affectedRecords,
        bool isSuccess,
        string? detail,
        CancellationToken cancellationToken)
    {
        context.B2CIntegrationLogs.Add(new B2CIntegrationLog
        {
            CompanyId = companyId,
            Source = source,
            Operation = operation,
            AffectedRecords = affectedRecords,
            IsSuccess = isSuccess,
            Detail = detail,
            CreatedAt = DateTimeOffset.UtcNow
        });
        await context.SaveChangesAsync(cancellationToken);
    }
}
