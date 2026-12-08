using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Inventory.StockCards;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Storefront.Commands.ImportB2CCatalogExcel;

[Authorize(Roles = RoleSets.Channels)]
public record ImportB2CCatalogExcelCommand(byte[] Content) : IRequest<ImportB2CCatalogExcelResult>;

public class ImportB2CCatalogExcelResult
{
    public int UpdatedCount { get; init; }

    public IReadOnlyList<string> Errors { get; init; } = [];
}

public class ImportB2CCatalogExcelCommandHandler : IRequestHandler<ImportB2CCatalogExcelCommand, ImportB2CCatalogExcelResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IB2CCatalogWorkbook _workbook;

    public ImportB2CCatalogExcelCommandHandler(IApplicationDbContext context, IB2CCatalogWorkbook workbook)
    {
        _context = context;
        _workbook = workbook;
    }

    public async Task<ImportB2CCatalogExcelResult> Handle(ImportB2CCatalogExcelCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        await B2CIsolatedStore.EnsureSeededAsync(_context, companyId, cancellationToken);

        IReadOnlyList<B2CCatalogExcelRow> rows;
        try
        {
            rows = _workbook.Read(request.Content);
        }
        catch (InvalidOperationException ex)
        {
            throw new ValidationException([new ValidationFailure("file", ex.Message)]);
        }

        if (rows.Count == 0)
        {
            throw new ValidationException([new ValidationFailure("file", "Excel'de güncellenecek satır yok.")]);
        }

        var codes = rows.Select(row => row.Code).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var cards = await _context.StockCards
            .Where(card => card.CompanyId == companyId && codes.Contains(card.Code))
            .ToListAsync(cancellationToken);
        var cardByCode = cards.ToDictionary(card => card.Code, StringComparer.OrdinalIgnoreCase);
        var categories = await _context.StockCategories
            .Where(category => category.CompanyId == companyId)
            .ToListAsync(cancellationToken);
        var categoryByCode = categories.ToDictionary(category => category.Code, StringComparer.OrdinalIgnoreCase);
        var cardIds = cards.Select(card => card.Id).ToList();
        var listings = await _context.B2CProductListings
            .Where(listing => cardIds.Contains(listing.ProductId))
            .ToListAsync(cancellationToken);
        var listingByProduct = listings.ToDictionary(listing => listing.ProductId);
        var prices = await _context.ProductChannelPrices
            .Where(price => price.CompanyId == companyId
                && cardIds.Contains(price.StockCardId)
                && price.Channel == SalesChannel.B2C)
            .ToListAsync(cancellationToken);

        var errors = new List<string>();
        var updated = 0;
        foreach (var row in rows)
        {
            if (!cardByCode.TryGetValue(row.Code, out var card))
            {
                errors.Add($"Satır {row.RowNumber}: ürün kodu bulunamadı ({row.Code}).");
                continue;
            }

            if (!listingByProduct.TryGetValue(card.Id, out var listing))
            {
                listing = await B2CIsolatedStore.GetOrCreateListingAsync(_context, card, prices, B2CIsolatedStore.SourceExcel, cancellationToken);
                listingByProduct[card.Id] = listing;
            }

            if (row.CategoryCode is not null)
            {
                if (!categoryByCode.TryGetValue(row.CategoryCode, out var category))
                {
                    errors.Add($"Satır {row.RowNumber}: kategori kodu bulunamadı ({row.CategoryCode}).");
                    continue;
                }

                card.CategoryId = category.Id;
            }

            if (row.IsPublished is bool publish)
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

            if (row.IsFeatured is bool featured)
            {
                if (featured && !listing.IsPublished)
                {
                    await StockCardStorefront.ApplyAsync(
                        _context, card, card.Slug, card.WebDescription, true, card.IsPublishedOnB2B,
                        card.B2BWholesalePrice, card.B2BMinOrderQuantity, cancellationToken);
                    listing.IsPublished = true;
                }

                listing.IsFeatured = featured && listing.IsPublished;
            }

            if (row.DisplayOrder is int order)
            {
                if (order < 0)
                {
                    errors.Add($"Satır {row.RowNumber}: sıra no negatif olamaz.");
                    continue;
                }

                listing.DisplayOrder = order;
            }

            if (row.SalePrice is decimal salePrice)
            {
                if (salePrice < 0)
                {
                    errors.Add($"Satır {row.RowNumber}: B2C fiyat negatif olamaz.");
                    continue;
                }

                listing.B2CPrice = salePrice;
            }

            listing.SyncSource = B2CIsolatedStore.SourceExcel;
            listing.LastSyncedAt = DateTimeOffset.UtcNow;
            var price = prices.FirstOrDefault(item => item.StockCardId == card.Id);
            B2CIsolatedStore.MirrorListingToLegacy(card, listing, price, companyId, created =>
            {
                _context.ProductChannelPrices.Add(created);
                prices.Add(created);
            });
            updated++;
        }

        if (updated == 0)
        {
            throw new ValidationException(errors.Select(message => new ValidationFailure("file", message)).ToList());
        }

        await _context.SaveChangesAsync(cancellationToken);
        await B2CIsolatedStore.WriteLogAsync(
            _context, companyId, B2CIsolatedStore.SourceExcel, "ImportExcel", updated, true,
            errors.Count == 0 ? null : string.Join("; ", errors), cancellationToken);
        return new ImportB2CCatalogExcelResult { UpdatedCount = updated, Errors = errors };
    }
}
