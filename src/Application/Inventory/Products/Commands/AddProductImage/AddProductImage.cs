using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Inventory.StockCards.Queries.GetStockCardDetail;
using Tasko.Domain.Entities;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Inventory.Products.Commands.AddProductImage;

[Authorize(Roles = RoleSets.InventoryWrite)]
public record AddProductImageCommand : IRequest<ProductImageDto>
{
    public int ProductId { get; init; }

    public string ImageUrl { get; init; } = string.Empty;

    public bool IsCover { get; init; }
}

public class AddProductImageCommandValidator : AbstractValidator<AddProductImageCommand>
{
    public AddProductImageCommandValidator()
    {
        RuleFor(command => command.ProductId).GreaterThan(0);
        RuleFor(command => command.ImageUrl)
            .NotEmpty()
            .MaximumLength(500)
            .Must(ProductImageUrls.IsSafe)
            .WithMessage("Görsel adresi http(s) veya yüklenen dosya yolu olmalı.");
    }
}

public static class ProductImageUrls
{
    public static bool IsSafe(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Contains("..", StringComparison.Ordinal))
        {
            return false;
        }

        var url = value.Trim();
        if (url.StartsWith('/'))
        {
            return url.StartsWith("/uploads/products/", StringComparison.Ordinal);
        }

        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }
}

public class AddProductImageCommandHandler : IRequestHandler<AddProductImageCommand, ProductImageDto>
{
    private readonly IApplicationDbContext _context;

    public AddProductImageCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<ProductImageDto> Handle(AddProductImageCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var card = await _context.StockCards.SingleOrDefaultAsync(
            item => item.Id == request.ProductId && item.CompanyId == companyId,
            cancellationToken);
        Guard.Against.NotFound(request.ProductId, card);

        var existing = await _context.ProductImages
            .Where(image => image.ProductId == card.Id)
            .ToListAsync(cancellationToken);
        var makeCover = request.IsCover || existing.Count == 0;
        if (makeCover)
        {
            foreach (var image in existing)
            {
                image.IsCover = false;
            }
        }

        var created = new ProductImage
        {
            ProductId = card.Id,
            ImageUrl = request.ImageUrl.Trim(),
            DisplayOrder = existing.Count == 0 ? 1 : existing.Max(image => image.DisplayOrder) + 1,
            IsCover = makeCover
        };
        _context.ProductImages.Add(created);
        await _context.SaveChangesAsync(cancellationToken);
        return new ProductImageDto
        {
            Id = created.Id,
            ImageUrl = created.ImageUrl,
            DisplayOrder = created.DisplayOrder,
            IsCover = created.IsCover
        };
    }
}

[Authorize(Roles = RoleSets.InventoryWrite)]
public record SetProductCoverImageCommand(int ProductId, int ImageId) : IRequest<ProductImageDto>;

public class SetProductCoverImageCommandHandler : IRequestHandler<SetProductCoverImageCommand, ProductImageDto>
{
    private readonly IApplicationDbContext _context;

    public SetProductCoverImageCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<ProductImageDto> Handle(SetProductCoverImageCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var owns = await _context.StockCards.AnyAsync(
            item => item.Id == request.ProductId && item.CompanyId == companyId,
            cancellationToken);
        if (!owns)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.ProductId), "Ürün bulunamadı.")]);
        }

        var images = await _context.ProductImages
            .Where(image => image.ProductId == request.ProductId)
            .ToListAsync(cancellationToken);
        var cover = images.SingleOrDefault(image => image.Id == request.ImageId);
        Guard.Against.NotFound(request.ImageId, cover);
        foreach (var image in images)
        {
            image.IsCover = image.Id == cover.Id;
        }

        await _context.SaveChangesAsync(cancellationToken);
        return new ProductImageDto
        {
            Id = cover.Id,
            ImageUrl = cover.ImageUrl,
            DisplayOrder = cover.DisplayOrder,
            IsCover = true
        };
    }
}
