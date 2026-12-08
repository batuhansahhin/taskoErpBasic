using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Sales.Storefront.Queries.GetB2CStorefrontCategories;

namespace Tasko.Application.Sales.Storefront.Commands.SaveB2CStorefrontCategory;

[Authorize(Roles = RoleSets.Channels)]
public record SaveB2CStorefrontCategoryCommand : IRequest<B2CStorefrontCategoryDto>
{
    public int Id { get; init; }

    public bool IsVisibleOnB2C { get; init; } = true;

    public int B2CMenuOrder { get; init; } = 100;

    public string? B2CDisplayName { get; init; }

    public string? CoverImageUrl { get; init; }

    public bool ShowAsCollectionBubble { get; init; }

    public string? CollectionBadge { get; init; }
}

public class SaveB2CStorefrontCategoryCommandValidator : AbstractValidator<SaveB2CStorefrontCategoryCommand>
{
    public SaveB2CStorefrontCategoryCommandValidator()
    {
        RuleFor(command => command.Id).GreaterThan(0);
        RuleFor(command => command.B2CMenuOrder).GreaterThanOrEqualTo(0);
        RuleFor(command => command.B2CDisplayName).MaximumLength(200);
        RuleFor(command => command.CoverImageUrl).MaximumLength(500);
        RuleFor(command => command.CollectionBadge).MaximumLength(40);
    }
}

public class SaveB2CStorefrontCategoryCommandHandler : IRequestHandler<SaveB2CStorefrontCategoryCommand, B2CStorefrontCategoryDto>
{
    private readonly IApplicationDbContext _context;

    public SaveB2CStorefrontCategoryCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<B2CStorefrontCategoryDto> Handle(SaveB2CStorefrontCategoryCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        await B2CIsolatedStore.EnsureSeededAsync(_context, companyId, cancellationToken);

        var category = await _context.StockCategories
            .SingleOrDefaultAsync(item => item.Id == request.Id && item.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.Id, category);

        var setting = await B2CIsolatedStore.GetOrCreateCategorySettingAsync(_context, category, cancellationToken);
        setting.IsVisibleOnB2C = request.IsVisibleOnB2C;
        setting.MenuOrder = request.B2CMenuOrder;
        setting.CoverImageUrl = string.IsNullOrWhiteSpace(request.CoverImageUrl) ? null : request.CoverImageUrl.Trim();
        setting.ShowAsCollectionBubble = request.ShowAsCollectionBubble
            || !string.IsNullOrWhiteSpace(request.CollectionBadge);
        setting.B2CDisplayName = string.IsNullOrWhiteSpace(request.B2CDisplayName)
            ? (string.IsNullOrWhiteSpace(request.CollectionBadge) ? null : request.CollectionBadge.Trim())
            : request.B2CDisplayName.Trim();

        B2CIsolatedStore.MirrorCategoryToLegacy(category, setting);
        await _context.SaveChangesAsync(cancellationToken);

        var productCount = await _context.StockCards.CountAsync(
            card => card.CompanyId == companyId && card.CategoryId == category.Id && card.IsActive,
            cancellationToken);

        return new B2CStorefrontCategoryDto
        {
            Id = category.Id,
            Code = category.Code,
            Name = setting.B2CDisplayName ?? category.Name,
            IsVisibleOnB2C = setting.IsVisibleOnB2C,
            B2CMenuOrder = setting.MenuOrder,
            B2CDisplayName = setting.B2CDisplayName,
            CoverImageUrl = setting.CoverImageUrl,
            ShowAsCollectionBubble = setting.ShowAsCollectionBubble,
            CollectionBadge = setting.ShowAsCollectionBubble ? setting.B2CDisplayName : null,
            ProductCount = productCount
        };
    }
}
