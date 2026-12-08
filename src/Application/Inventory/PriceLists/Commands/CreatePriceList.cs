using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Inventory.PriceLists.Commands;

[Authorize(Roles = "Administrator,StockClerk,Finance")]
public record CreatePriceListCommand : IRequest<int>
{
    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public PriceKind Kind { get; init; }

    public DateOnly? ValidFrom { get; init; }

    public DateOnly? ValidTo { get; init; }

    public bool IsActive { get; init; } = true;

    public string? Description { get; init; }

    public List<PriceListItemInput> Items { get; init; } = [];
}

public class CreatePriceListCommandValidator : AbstractValidator<CreatePriceListCommand>
{
    private readonly IApplicationDbContext _context;

    public CreatePriceListCommandValidator(IApplicationDbContext context)
    {
        _context = context;

        RuleFor(v => v.Code)
            .NotEmpty().MaximumLength(32)
            .MustAsync(CodeIsFree).WithMessage("Bu fiyat listesi kodu kullanılıyor.");

        RuleFor(v => v.Name)
            .NotEmpty().MaximumLength(200);

        RuleFor(v => v.Kind).IsInEnum();
        RuleFor(v => v.Description).MaximumLength(500);
        RuleFor(v => v.ValidTo)
            .Must((cmd, validTo) => !cmd.ValidFrom.HasValue || !validTo.HasValue || validTo.Value >= cmd.ValidFrom.Value)
            .WithMessage("Bitiş tarihi başlangıç tarihinden önce olamaz.");

        RuleForEach(v => v.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.StockCardId).GreaterThan(0);
            item.RuleFor(i => i.UnitPrice).GreaterThanOrEqualTo(0);
            item.RuleFor(i => i.DiscountRate).InclusiveBetween(0, 100);
        });
    }

    private async Task<bool> CodeIsFree(string code, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var normalized = code.Trim();
        return !await _context.PriceLists.AnyAsync(
            p => p.CompanyId == companyId && p.Code == normalized,
            cancellationToken);
    }
}

public class CreatePriceListCommandHandler : IRequestHandler<CreatePriceListCommand, int>
{
    private readonly IApplicationDbContext _context;

    public CreatePriceListCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CreatePriceListCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);

        var entity = new PriceList
        {
            CompanyId = companyId,
            Code = request.Code.Trim(),
            Name = request.Name.Trim(),
            Kind = request.Kind,
            CurrencyCode = "TRY",
            ValidFrom = request.ValidFrom,
            ValidTo = request.ValidTo,
            IsActive = request.IsActive,
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim()
        };

        var distinctItems = request.Items
            .GroupBy(i => i.StockCardId)
            .Select(g => g.Last());

        foreach (var item in distinctItems)
        {
            entity.Items.Add(new PriceListItem
            {
                StockCardId = item.StockCardId,
                UnitPrice = decimal.Round(item.UnitPrice, 4, MidpointRounding.AwayFromZero),
                DiscountRate = decimal.Round(item.DiscountRate, 2, MidpointRounding.AwayFromZero)
            });
        }

        _context.PriceLists.Add(entity);
        await _context.SaveChangesAsync(cancellationToken);

        return entity.Id;
    }
}
