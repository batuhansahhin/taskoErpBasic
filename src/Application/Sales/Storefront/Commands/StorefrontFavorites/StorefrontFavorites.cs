using Tasko.Application.Common.Security;
using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Sales.Storefront.Queries.GetStorefrontCatalog;
using Tasko.Domain.Entities;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Storefront.Commands.StorefrontFavorites;

[PortalAuthorize(PortalAudience.StorefrontCustomer)]
public record GetStorefrontFavoritesQuery : IRequest<IReadOnlyList<StorefrontProductDto>>;

[PortalAuthorize(PortalAudience.StorefrontCustomer)]
public record AddStorefrontFavoriteCommand(string Slug) : IRequest<IReadOnlyList<StorefrontProductDto>>;

[PortalAuthorize(PortalAudience.StorefrontCustomer)]
public record RemoveStorefrontFavoriteCommand(string Slug) : IRequest<IReadOnlyList<StorefrontProductDto>>;

[PortalAuthorize(PortalAudience.StorefrontCustomer)]
public record MergeStorefrontFavoritesCommand : IRequest<IReadOnlyList<StorefrontProductDto>>
{
    public List<string> Slugs { get; init; } = [];
}

public class AddStorefrontFavoriteCommandValidator : AbstractValidator<AddStorefrontFavoriteCommand>
{
    public AddStorefrontFavoriteCommandValidator()
    {
        RuleFor(command => command.Slug).NotEmpty().MaximumLength(150);
    }
}

public class RemoveStorefrontFavoriteCommandValidator : AbstractValidator<RemoveStorefrontFavoriteCommand>
{
    public RemoveStorefrontFavoriteCommandValidator()
    {
        RuleFor(command => command.Slug).NotEmpty().MaximumLength(150);
    }
}

public class MergeStorefrontFavoritesCommandValidator : AbstractValidator<MergeStorefrontFavoritesCommand>
{
    public MergeStorefrontFavoritesCommandValidator()
    {
        RuleFor(command => command.Slugs).NotNull();
        RuleForEach(command => command.Slugs).NotEmpty().MaximumLength(150);
        RuleFor(command => command.Slugs).Must(items => items.Count <= 100).WithMessage("En fazla 100 favori birleştirilebilir.");
    }
}

public class GetStorefrontFavoritesQueryHandler : IRequestHandler<GetStorefrontFavoritesQuery, IReadOnlyList<StorefrontProductDto>>
{
    private readonly IPortalUser _portal;
    private readonly IApplicationDbContext _context;

    public GetStorefrontFavoritesQueryHandler(IApplicationDbContext context, IPortalUser portal)
    {
        _portal = portal;
        _context = context;
    }

    public Task<IReadOnlyList<StorefrontProductDto>> Handle(GetStorefrontFavoritesQuery request, CancellationToken cancellationToken)
        => StorefrontFavoriteBook.ListAsync(_context, _portal.StorefrontCustomerId, cancellationToken);
}

public class AddStorefrontFavoriteCommandHandler : IRequestHandler<AddStorefrontFavoriteCommand, IReadOnlyList<StorefrontProductDto>>
{
    private readonly IPortalUser _portal;
    private readonly IApplicationDbContext _context;

    public AddStorefrontFavoriteCommandHandler(IApplicationDbContext context, IPortalUser portal)
    {
        _portal = portal;
        _context = context;
    }

    public async Task<IReadOnlyList<StorefrontProductDto>> Handle(AddStorefrontFavoriteCommand request, CancellationToken cancellationToken)
    {
        await StorefrontFavoriteBook.EnsureCustomerAsync(_context, _portal.StorefrontCustomerId, cancellationToken);
        var card = await StorefrontFavoriteBook.RequirePublishedCardAsync(_context, request.Slug, cancellationToken);
        var exists = await _context.StorefrontFavorites.AnyAsync(
            item => item.CustomerId == _portal.StorefrontCustomerId && item.StockCardId == card.Id,
            cancellationToken);
        if (!exists)
        {
            _context.StorefrontFavorites.Add(new StorefrontFavorite
            {
                CustomerId = _portal.StorefrontCustomerId,
                StockCardId = card.Id,
                CreatedAt = DateTimeOffset.UtcNow
            });
            await _context.SaveChangesAsync(cancellationToken);
        }

        return await StorefrontFavoriteBook.ListAsync(_context, _portal.StorefrontCustomerId, cancellationToken);
    }
}

public class RemoveStorefrontFavoriteCommandHandler : IRequestHandler<RemoveStorefrontFavoriteCommand, IReadOnlyList<StorefrontProductDto>>
{
    private readonly IPortalUser _portal;
    private readonly IApplicationDbContext _context;

    public RemoveStorefrontFavoriteCommandHandler(IApplicationDbContext context, IPortalUser portal)
    {
        _portal = portal;
        _context = context;
    }

    public async Task<IReadOnlyList<StorefrontProductDto>> Handle(RemoveStorefrontFavoriteCommand request, CancellationToken cancellationToken)
    {
        await StorefrontFavoriteBook.EnsureCustomerAsync(_context, _portal.StorefrontCustomerId, cancellationToken);
        var slug = request.Slug.Trim();
        var row = await _context.StorefrontFavorites
            .Include(item => item.StockCard)
            .SingleOrDefaultAsync(
                item => item.CustomerId == _portal.StorefrontCustomerId && item.StockCard.Slug == slug,
                cancellationToken);
        if (row is not null)
        {
            _context.StorefrontFavorites.Remove(row);
            await _context.SaveChangesAsync(cancellationToken);
        }

        return await StorefrontFavoriteBook.ListAsync(_context, _portal.StorefrontCustomerId, cancellationToken);
    }
}

public class MergeStorefrontFavoritesCommandHandler : IRequestHandler<MergeStorefrontFavoritesCommand, IReadOnlyList<StorefrontProductDto>>
{
    private readonly IPortalUser _portal;
    private readonly IApplicationDbContext _context;

    public MergeStorefrontFavoritesCommandHandler(IApplicationDbContext context, IPortalUser portal)
    {
        _portal = portal;
        _context = context;
    }

    public async Task<IReadOnlyList<StorefrontProductDto>> Handle(MergeStorefrontFavoritesCommand request, CancellationToken cancellationToken)
    {
        await StorefrontFavoriteBook.EnsureCustomerAsync(_context, _portal.StorefrontCustomerId, cancellationToken);
        var slugs = request.Slugs
            .Select(item => item.Trim())
            .Where(item => item.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(100)
            .ToList();
        if (slugs.Count == 0)
        {
            return await StorefrontFavoriteBook.ListAsync(_context, _portal.StorefrontCustomerId, cancellationToken);
        }

        var cards = await _context.StockCards.AsNoTracking()
            .Where(card => card.IsActive && card.IsPublishedOnB2C && card.Slug != null && slugs.Contains(card.Slug))
            .Select(card => new { card.Id, card.Slug })
            .ToListAsync(cancellationToken);
        var existing = await _context.StorefrontFavorites
            .Where(item => item.CustomerId == _portal.StorefrontCustomerId)
            .Select(item => item.StockCardId)
            .ToListAsync(cancellationToken);
        var known = existing.ToHashSet();
        foreach (var card in cards)
        {
            if (known.Add(card.Id))
            {
                _context.StorefrontFavorites.Add(new StorefrontFavorite
                {
                    CustomerId = _portal.StorefrontCustomerId,
                    StockCardId = card.Id,
                    CreatedAt = DateTimeOffset.UtcNow
                });
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        return await StorefrontFavoriteBook.ListAsync(_context, _portal.StorefrontCustomerId, cancellationToken);
    }
}

internal static class StorefrontFavoriteBook
{
    public static async Task EnsureCustomerAsync(IApplicationDbContext context, int customerId, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(context, cancellationToken);
        var exists = await context.StorefrontCustomers.AnyAsync(
            item => item.Id == customerId && item.CompanyId == companyId,
            cancellationToken);
        if (!exists)
        {
            throw new ValidationException([new ValidationFailure(nameof(customerId), "Müşteri bulunamadı.")]);
        }
    }

    public static async Task<StockCard> RequirePublishedCardAsync(
        IApplicationDbContext context,
        string slug,
        CancellationToken cancellationToken)
    {
        var normalized = slug.Trim();
        var card = await context.StockCards.AsNoTracking()
            .SingleOrDefaultAsync(
                item => item.IsActive && item.IsPublishedOnB2C && item.Slug == normalized,
                cancellationToken);
        if (card is null)
        {
            throw new ValidationException([new ValidationFailure(nameof(slug), "Ürün bulunamadı.")]);
        }

        return card;
    }

    public static async Task<IReadOnlyList<StorefrontProductDto>> ListAsync(
        IApplicationDbContext context,
        int customerId,
        CancellationToken cancellationToken)
    {
        await EnsureCustomerAsync(context, customerId, cancellationToken);
        var favorites = await context.StorefrontFavorites.AsNoTracking()
            .Include(item => item.StockCard)
            .ThenInclude(card => card.Category)
            .Where(item => item.CustomerId == customerId)
            .ToListAsync(cancellationToken);
        var cards = favorites
            .OrderByDescending(item => item.CreatedAt)
            .Select(item => item.StockCard)
            .Where(card => card.IsActive && card.IsPublishedOnB2C && !string.IsNullOrWhiteSpace(card.Slug))
            .ToList();
        if (cards.Count == 0)
        {
            return [];
        }

        var snapshot = await StorefrontStock.LoadAsync(context, cards, cancellationToken);
        return cards.Select(card => StorefrontStock.ToListItem(card, snapshot)).ToList();
    }
}
