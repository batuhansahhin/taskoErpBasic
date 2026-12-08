using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.Marketplace;

internal sealed record OrderBarcodeMatch(
    Dictionary<string, StockCard> Resolved,
    IReadOnlyList<string> Missing,
    List<MarketplaceProductMapping> Mappings);

internal static class OrderBarcodes
{
    public static async Task<OrderBarcodeMatch> MatchAsync(
        IApplicationDbContext context,
        int companyId,
        SalesChannel channel,
        IReadOnlyCollection<string> barcodes,
        CancellationToken cancellationToken)
    {
        var wanted = barcodes
            .Where(barcode => !string.IsNullOrWhiteSpace(barcode))
            .Select(barcode => barcode.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var mappings = await context.MarketplaceProductMappings
            .Where(item => item.CompanyId == companyId && item.Channel == channel)
            .ToListAsync(cancellationToken);
        var cards = await context.StockCards
            .Where(item => item.CompanyId == companyId && item.IsActive)
            .ToListAsync(cancellationToken);
        var extras = await context.StockCardBarcodes
            .Where(item => item.CompanyId == companyId)
            .ToListAsync(cancellationToken);
        var resolved = new Dictionary<string, StockCard>(StringComparer.OrdinalIgnoreCase);
        var missing = new List<string>();
        foreach (var barcode in wanted)
        {
            var mapping = mappings.FirstOrDefault(item => string.Equals(item.ExternalBarcode, barcode, StringComparison.OrdinalIgnoreCase));
            var card = mapping is null ? null : cards.FirstOrDefault(item => item.Id == mapping.StockCardId);
            card ??= cards.FirstOrDefault(item => string.Equals(item.Barcode, barcode, StringComparison.OrdinalIgnoreCase));
            if (card is null)
            {
                var extra = extras.FirstOrDefault(item => string.Equals(item.Barcode, barcode, StringComparison.OrdinalIgnoreCase));
                if (extra is not null)
                {
                    card = cards.FirstOrDefault(item => item.Id == extra.StockCardId);
                }
            }

            if (card is null)
            {
                missing.Add(barcode);
            }
            else
            {
                resolved[barcode] = card;
            }
        }

        var used = mappings.Where(item => wanted.Any(barcode => string.Equals(item.ExternalBarcode, barcode, StringComparison.OrdinalIgnoreCase))).ToList();
        return new OrderBarcodeMatch(resolved, missing, used);
    }
}
