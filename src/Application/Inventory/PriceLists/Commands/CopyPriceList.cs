using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Entities;

namespace Tasko.Application.Inventory.PriceLists.Commands;

[Authorize(Roles = "Administrator,StockClerk,Finance")]
public record CopyPriceListCommand : IRequest<int>
{
    public int SourceId { get; init; }

    public string NewCode { get; init; } = string.Empty;

    public string NewName { get; init; } = string.Empty;

    public decimal AdjustmentPercent { get; init; }

    public DateOnly? ValidFrom { get; init; }

    public DateOnly? ValidTo { get; init; }
}

public class CopyPriceListCommandValidator : AbstractValidator<CopyPriceListCommand>
{
    private readonly IApplicationDbContext _context;

    public CopyPriceListCommandValidator(IApplicationDbContext context)
    {
        _context = context;

        RuleFor(v => v.NewCode)
            .NotEmpty().MaximumLength(32)
            .MustAsync(CodeIsFree).WithMessage("Bu fiyat listesi kodu kullanılıyor.");

        RuleFor(v => v.NewName).NotEmpty().MaximumLength(200);
        RuleFor(v => v.AdjustmentPercent).InclusiveBetween(-99m, 500m);
        RuleFor(v => v.ValidTo)
            .Must((cmd, validTo) => !cmd.ValidFrom.HasValue || !validTo.HasValue || validTo.Value >= cmd.ValidFrom.Value)
            .WithMessage("Bitiş tarihi başlangıç tarihinden önce olamaz.");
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

public class CopyPriceListCommandHandler : IRequestHandler<CopyPriceListCommand, int>
{
    private readonly IApplicationDbContext _context;

    public CopyPriceListCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CopyPriceListCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);

        var source = await _context.PriceLists
            .AsNoTracking()
            .Include(p => p.Items)
            .SingleOrDefaultAsync(p => p.Id == request.SourceId && p.CompanyId == companyId, cancellationToken);

        Guard.Against.NotFound(request.SourceId, source);

        var factor = 1m + (request.AdjustmentPercent / 100m);

        var copy = new PriceList
        {
            CompanyId = companyId,
            Code = request.NewCode.Trim(),
            Name = request.NewName.Trim(),
            Kind = source.Kind,
            CurrencyCode = source.CurrencyCode,
            ValidFrom = request.ValidFrom ?? source.ValidFrom,
            ValidTo = request.ValidTo ?? source.ValidTo,
            IsActive = true,
            Description = source.Description
        };

        foreach (var item in source.Items)
        {
            var adjusted = Math.Max(0m, decimal.Round(item.UnitPrice * factor, 4, MidpointRounding.AwayFromZero));
            copy.Items.Add(new PriceListItem
            {
                StockCardId = item.StockCardId,
                UnitPrice = adjusted,
                DiscountRate = item.DiscountRate
            });
        }

        _context.PriceLists.Add(copy);
        await _context.SaveChangesAsync(cancellationToken);

        return copy.Id;
    }
}
