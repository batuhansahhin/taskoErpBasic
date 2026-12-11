using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Logging;
using Tasko.Application.Common.Security;
using Tasko.Application.SystemLogs;

namespace Tasko.Application.Sales.Storefront.Queries.ExportB2CCatalogExcel;

[Authorize(Roles = RoleSets.Channels)]
public record ExportB2CCatalogExcelQuery : IRequest<B2CCatalogExcelFileDto>;

public class B2CCatalogExcelFileDto
{
    public string FileName { get; init; } = string.Empty;

    public byte[] Content { get; init; } = [];
}

public class ExportB2CCatalogExcelQueryHandler : IRequestHandler<ExportB2CCatalogExcelQuery, B2CCatalogExcelFileDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IB2CCatalogWorkbook _workbook;
    private readonly IAuditTrail _audit;

    public ExportB2CCatalogExcelQueryHandler(IApplicationDbContext context, IB2CCatalogWorkbook workbook, IAuditTrail audit)
    {
        _context = context;
        _workbook = workbook;
        _audit = audit;
    }

    public async Task<B2CCatalogExcelFileDto> Handle(ExportB2CCatalogExcelQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        await B2CIsolatedStore.EnsureSeededAsync(_context, companyId, cancellationToken);

        var cards = await _context.StockCards.AsNoTracking()
            .Include(card => card.Category)
            .Where(card => card.CompanyId == companyId && card.IsActive && card.CanSell)
            .ToListAsync(cancellationToken);
        var listings = await _context.B2CProductListings.AsNoTracking()
            .Where(listing => cards.Select(card => card.Id).Contains(listing.ProductId))
            .ToListAsync(cancellationToken);
        var listingByProduct = listings.ToDictionary(listing => listing.ProductId);

        var rows = cards
            .OrderBy(card => listingByProduct.TryGetValue(card.Id, out var listing) ? listing.DisplayOrder : card.B2CDisplayOrder)
            .ThenBy(card => card.Code)
            .Select(card =>
            {
                listingByProduct.TryGetValue(card.Id, out var listing);
                return new B2CCatalogExportLine(
                    card.Code,
                    card.Name,
                    card.Category.Code,
                    card.Category.Name,
                    listing?.IsPublished ?? card.IsPublishedOnB2C,
                    listing?.B2CPrice ?? 0m,
                    listing?.IsFeatured ?? card.IsFeaturedOnB2C,
                    listing?.DisplayOrder ?? card.B2CDisplayOrder);
            }).ToList();

        var file = new B2CCatalogExcelFileDto
        {
            Content = _workbook.Export(rows),
            FileName = $"b2c-katalog-{DateTime.UtcNow:yyyyMMdd-HHmm}.xlsx"
        };
        await _audit.RecordExportAsync("b2cCatalog", file.FileName, rows.Count, "Excel");
        return file;
    }
}
