using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Inventory.StockCategories;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Inventory.StockCategories.Commands.CreateStockCategory;

[Authorize(Roles = "Administrator,StockClerk")]
public record CreateStockCategoryCommand : IRequest<int>
{
    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public int? ParentCategoryId { get; init; }

    public StockCardType? CardType { get; init; }

    public string? UnitCode { get; init; }

    public bool? CanPurchase { get; init; }

    public bool? CanSell { get; init; }

    public decimal? PurchaseVatRate { get; init; }

    public decimal? SalesVatRate { get; init; }

    public decimal DefaultVatRate { get; init; } = 20m;

    public decimal DefaultPackagingCost { get; init; }

    public decimal DefaultCommissionRate { get; init; }
}

public class CreateStockCategoryCommandValidator : AbstractValidator<CreateStockCategoryCommand>
{
    private readonly IApplicationDbContext _context;

    public CreateStockCategoryCommandValidator(IApplicationDbContext context)
    {
        _context = context;
        RuleFor(v => v.Code).NotEmpty().MaximumLength(16).Matches("^[A-Za-z0-9.]+$")
            .WithMessage("Kategori kodu harf, rakam ve noktadan oluşur.");
        RuleFor(v => v.Code).MustAsync(CodeIsFree).WithMessage("Bu kategori kodu kullanılıyor.");
        RuleFor(v => v.Name).NotEmpty().MaximumLength(200).WithMessage("Kategori adı zorunludur.");
        RuleFor(v => v.ParentCategoryId).MustAsync((id, ct) => ParentIsValid(id, null, ct))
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

    private async Task<bool> CodeIsFree(string code, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var normalized = code.Trim();
        return !await _context.StockCategories.AnyAsync(
            category => category.CompanyId == companyId && category.Code == normalized,
            cancellationToken);
    }

    private async Task<bool> ParentIsValid(int? parentId, int? selfId, CancellationToken cancellationToken)
    {
        return await CategoryParent.IsValid(_context, parentId, selfId, cancellationToken);
    }
}

public class CreateStockCategoryCommandHandler : IRequestHandler<CreateStockCategoryCommand, int>
{
    private readonly IApplicationDbContext _context;

    public CreateStockCategoryCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CreateStockCategoryCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        StockCategory? parent = null;
        if (request.ParentCategoryId is > 0)
        {
            parent = await _context.StockCategories.SingleOrDefaultAsync(
                item => item.Id == request.ParentCategoryId && item.CompanyId == companyId,
                cancellationToken);
            Guard.Against.NotFound(request.ParentCategoryId.Value, parent);
        }

        var unitCode = string.IsNullOrWhiteSpace(request.UnitCode)
            ? (parent?.UnitCode ?? "AD")
            : request.UnitCode.Trim().ToUpperInvariant();
        var purchaseVat = request.PurchaseVatRate ?? request.DefaultVatRate;
        var salesVat = request.SalesVatRate ?? request.DefaultVatRate;

        var category = new StockCategory
        {
            CompanyId = companyId,
            Code = request.Code.Trim(),
            Name = request.Name.Trim(),
            ParentId = parent?.Id,
            CardType = request.CardType ?? parent?.CardType ?? StockCardType.Commercial,
            UnitCode = unitCode,
            CanPurchase = request.CanPurchase ?? parent?.CanPurchase ?? true,
            CanSell = request.CanSell ?? parent?.CanSell ?? true,
            DefaultVatRate = salesVat,
            PurchaseVatRate = purchaseVat,
            SalesVatRate = salesVat,
            DefaultPackagingCost = request.DefaultPackagingCost,
            DefaultCommissionRate = request.DefaultCommissionRate
        };
        _context.StockCategories.Add(category);
        await _context.SaveChangesAsync(cancellationToken);
        return category.Id;
    }
}
