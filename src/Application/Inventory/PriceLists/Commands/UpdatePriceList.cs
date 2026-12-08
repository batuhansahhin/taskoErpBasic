using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Entities;

namespace Tasko.Application.Inventory.PriceLists.Commands;

[Authorize(Roles = "Administrator,StockClerk,Finance")]
public record UpdatePriceListCommand : IRequest
{
    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public DateOnly? ValidFrom { get; init; }

    public DateOnly? ValidTo { get; init; }

    public bool IsActive { get; init; } = true;

    public string? Description { get; init; }

    public List<PriceListItemInput> Items { get; init; } = [];
}

public class UpdatePriceListCommandValidator : AbstractValidator<UpdatePriceListCommand>
{
    public UpdatePriceListCommandValidator()
    {
        RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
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
}

public class UpdatePriceListCommandHandler : IRequestHandler<UpdatePriceListCommand>
{
    private readonly IApplicationDbContext _context;

    public UpdatePriceListCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(UpdatePriceListCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);

        var entity = await _context.PriceLists
            .Include(p => p.Items)
            .SingleOrDefaultAsync(p => p.Id == request.Id && p.CompanyId == companyId, cancellationToken);

        Guard.Against.NotFound(request.Id, entity);

        entity.Name = request.Name.Trim();
        entity.ValidFrom = request.ValidFrom;
        entity.ValidTo = request.ValidTo;
        entity.IsActive = request.IsActive;
        entity.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();

        _context.PriceListItems.RemoveRange(entity.Items);
        entity.Items.Clear();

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

        await _context.SaveChangesAsync(cancellationToken);
    }
}
