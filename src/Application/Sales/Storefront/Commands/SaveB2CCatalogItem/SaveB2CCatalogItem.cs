using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Inventory.StockCards;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.Storefront.Commands.SaveB2CCatalogItem;

[Authorize(Roles = RoleSets.Channels)]
public record SaveB2CCatalogItemCommand : IRequest
{
    public int StockCardId { get; init; }

    public int CategoryId { get; init; }

    public bool IsPublished { get; init; }

    public decimal SalePrice { get; init; }

    public bool IsFeatured { get; init; }

    public int DisplayOrder { get; init; } = 100;
}

public class SaveB2CCatalogItemCommandValidator : AbstractValidator<SaveB2CCatalogItemCommand>
{
    public SaveB2CCatalogItemCommandValidator()
    {
        RuleFor(command => command.StockCardId).GreaterThan(0);
        RuleFor(command => command.CategoryId).GreaterThan(0).WithMessage("Kategori zorunludur.");
        RuleFor(command => command.SalePrice).GreaterThanOrEqualTo(0).WithMessage("Vitrin fiyatı negatif olamaz.");
        RuleFor(command => command.DisplayOrder).GreaterThanOrEqualTo(0).WithMessage("Sıra no negatif olamaz.");
    }
}

public class SaveB2CCatalogItemCommandHandler : IRequestHandler<SaveB2CCatalogItemCommand>
{
    private readonly IApplicationDbContext _context;

    public SaveB2CCatalogItemCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(SaveB2CCatalogItemCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        await B2CIsolatedStore.EnsureSeededAsync(_context, companyId, cancellationToken);

        var card = await _context.StockCards
            .SingleOrDefaultAsync(item => item.Id == request.StockCardId && item.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.StockCardId, card);

        var category = await _context.StockCategories
            .SingleOrDefaultAsync(item => item.Id == request.CategoryId && item.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.CategoryId, category);
        card.CategoryId = category.Id;

        await StockCardStorefront.ApplyAsync(
            _context,
            card,
            card.Slug,
            card.WebDescription,
            request.IsPublished,
            card.IsPublishedOnB2B,
            card.B2BWholesalePrice,
            card.B2BMinOrderQuantity,
            cancellationToken);

        var listing = await B2CIsolatedStore.GetOrCreateListingAsync(_context, card, null, B2CIsolatedStore.SourcePanel, cancellationToken);
        listing.IsPublished = request.IsPublished;
        listing.IsFeatured = request.IsPublished && request.IsFeatured;
        listing.DisplayOrder = request.DisplayOrder;
        listing.B2CPrice = request.SalePrice;
        listing.SyncSource = B2CIsolatedStore.SourcePanel;
        listing.LastSyncedAt = DateTimeOffset.UtcNow;

        var price = await _context.ProductChannelPrices
            .SingleOrDefaultAsync(item => item.StockCardId == card.Id && item.Channel == SalesChannel.B2C, cancellationToken);
        B2CIsolatedStore.MirrorListingToLegacy(card, listing, price, companyId, created =>
        {
            _context.ProductChannelPrices.Add(created);
            price = created;
        });

        await _context.SaveChangesAsync(cancellationToken);
        await B2CIsolatedStore.WriteLogAsync(
            _context, companyId, B2CIsolatedStore.SourcePanel, "SaveCatalogItem", 1, true,
            $"ProductId={card.Id}; Published={listing.IsPublished}; Price={listing.B2CPrice}", cancellationToken);
    }
}
