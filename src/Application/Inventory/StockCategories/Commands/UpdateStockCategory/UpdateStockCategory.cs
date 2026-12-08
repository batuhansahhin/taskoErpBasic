using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Inventory.StockCategories;
using Tasko.Domain.Enums;

namespace Tasko.Application.Inventory.StockCategories.Commands.UpdateStockCategory;

[Authorize(Roles = "Administrator,StockClerk")]
public record UpdateStockCategoryCommand : IRequest
{
    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public int? ParentCategoryId { get; init; }

    public StockCardType? CardType { get; init; }

    public string? UnitCode { get; init; }

    public bool? CanPurchase { get; init; }

    public bool? CanSell { get; init; }

    public decimal? PurchaseVatRate { get; init; }

    public decimal? SalesVatRate { get; init; }

    public decimal DefaultVatRate { get; init; }

    public decimal DefaultPackagingCost { get; init; }

    public decimal DefaultCommissionRate { get; init; }
}

public class UpdateStockCategoryCommandValidator : AbstractValidator<UpdateStockCategoryCommand>
{
    private readonly IApplicationDbContext _context;

    public UpdateStockCategoryCommandValidator(IApplicationDbContext context)
    {
        _context = context;
        RuleFor(v => v.Id).GreaterThan(0);
        RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
        RuleFor(v => v.ParentCategoryId).MustAsync((command, parentId, ct) => CategoryParent.IsValid(_context, parentId, command.Id, ct))
            .WithMessage("Üst kategori bulunamadı.");
        RuleFor(v => v.DefaultVatRate).Must(rate => rate is 1m or 10m or 20m)
            .WithMessage("KDV %1, %10 veya %20 olabilir.");
        RuleFor(v => v.DefaultPackagingCost).GreaterThanOrEqualTo(0);
        RuleFor(v => v.DefaultCommissionRate).InclusiveBetween(0, 100);
        RuleFor(v => v.UnitCode).MaximumLength(8).When(v => !string.IsNullOrWhiteSpace(v.UnitCode));
        RuleFor(v => v.CardType).IsInEnum().When(v => v.CardType.HasValue);
        RuleFor(v => v.PurchaseVatRate).InclusiveBetween(0, 100).When(v => v.PurchaseVatRate.HasValue);
        RuleFor(v => v.SalesVatRate).InclusiveBetween(0, 100).When(v => v.SalesVatRate.HasValue);
    }
}

public class UpdateStockCategoryCommandHandler : IRequestHandler<UpdateStockCategoryCommand>
{
    private readonly IApplicationDbContext _context;

    public UpdateStockCategoryCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(UpdateStockCategoryCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var category = await _context.StockCategories.SingleOrDefaultAsync(
            item => item.Id == request.Id && item.CompanyId == companyId,
            cancellationToken);
        Guard.Against.NotFound(request.Id, category);

        category.Name = request.Name.Trim();
        category.ParentId = request.ParentCategoryId is > 0 ? request.ParentCategoryId : null;
        if (request.CardType.HasValue) category.CardType = request.CardType.Value;
        if (!string.IsNullOrWhiteSpace(request.UnitCode)) category.UnitCode = request.UnitCode.Trim().ToUpperInvariant();
        if (request.CanPurchase.HasValue) category.CanPurchase = request.CanPurchase.Value;
        if (request.CanSell.HasValue) category.CanSell = request.CanSell.Value;
        var purchaseVat = request.PurchaseVatRate ?? request.DefaultVatRate;
        var salesVat = request.SalesVatRate ?? request.DefaultVatRate;
        category.DefaultVatRate = salesVat;
        category.PurchaseVatRate = purchaseVat;
        category.SalesVatRate = salesVat;
        category.DefaultPackagingCost = request.DefaultPackagingCost;
        category.DefaultCommissionRate = request.DefaultCommissionRate;
        await _context.SaveChangesAsync(cancellationToken);
    }
}
