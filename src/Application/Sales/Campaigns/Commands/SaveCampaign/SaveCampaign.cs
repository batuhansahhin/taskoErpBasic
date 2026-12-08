using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Sales.Campaigns.Queries.GetCampaigns;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.Campaigns.Commands.SaveCampaign;

[Authorize(Roles = RoleSets.Channels)]
public record SaveCampaignCommand : IRequest<CampaignDto>
{
    public int? Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public CampaignChannelScope ChannelScope { get; init; }

    public CampaignDiscountType DiscountType { get; init; }

    public decimal DiscountValue { get; init; }

    public int? BuyQuantity { get; init; }

    public int? PayQuantity { get; init; }

    public decimal? MinCartAmount { get; init; }

    public CampaignTargetMode TargetMode { get; init; }

    public DateTimeOffset StartsAt { get; init; }

    public DateTimeOffset EndsAt { get; init; }

    public bool IsActive { get; init; } = true;

    public List<CampaignTargetInput> Targets { get; init; } = [];
}

public record CampaignTargetInput
{
    public int? StockCardId { get; init; }

    public int? CategoryId { get; init; }
}

public class SaveCampaignCommandValidator : AbstractValidator<SaveCampaignCommand>
{
    public SaveCampaignCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(200);
        RuleFor(command => command.ChannelScope).IsInEnum().WithMessage("Kampanya kanalı B2C veya Tümü olmalı.");
        RuleFor(command => command.DiscountValue).GreaterThanOrEqualTo(0);
        RuleFor(command => command.EndsAt).GreaterThan(command => command.StartsAt)
            .WithMessage("Bitiş tarihi başlangıçtan sonra olmalı.");
        RuleFor(command => command.BuyQuantity)
            .GreaterThan(0)
            .When(command => command.DiscountType == CampaignDiscountType.BuyXPayY);
        RuleFor(command => command.PayQuantity)
            .GreaterThanOrEqualTo(0)
            .When(command => command.DiscountType == CampaignDiscountType.BuyXPayY);
    }
}

public class SaveCampaignCommandHandler : IRequestHandler<SaveCampaignCommand, CampaignDto>
{
    private readonly IApplicationDbContext _context;

    public SaveCampaignCommandHandler(IApplicationDbContext context) => _context = context;

    public async Task<CampaignDto> Handle(SaveCampaignCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        Campaign campaign;
        if (request.Id is int id)
        {
            var existing = await _context.Campaigns
                .Include(item => item.Targets)
                .SingleOrDefaultAsync(item => item.Id == id && item.CompanyId == companyId, cancellationToken);
            campaign = Guard.Against.NotFound(id, existing);
            _context.CampaignTargets.RemoveRange(campaign.Targets);
            campaign.Targets.Clear();
        }
        else
        {
            campaign = new Campaign { CompanyId = companyId };
            _context.Campaigns.Add(campaign);
        }

        campaign.Name = request.Name.Trim();
        campaign.ChannelScope = request.ChannelScope;
        campaign.DiscountType = request.DiscountType;
        campaign.DiscountValue = request.DiscountValue;
        campaign.BuyQuantity = request.DiscountType == CampaignDiscountType.BuyXPayY ? request.BuyQuantity : null;
        campaign.PayQuantity = request.DiscountType == CampaignDiscountType.BuyXPayY ? request.PayQuantity : null;
        campaign.MinCartAmount = request.DiscountType == CampaignDiscountType.CartThreshold ? request.MinCartAmount : null;
        campaign.TargetMode = request.TargetMode;
        campaign.StartsAt = request.StartsAt;
        campaign.EndsAt = request.EndsAt;
        campaign.IsActive = request.IsActive;

        foreach (var target in request.Targets.Where(item => item.StockCardId is > 0 || item.CategoryId is > 0))
        {
            campaign.Targets.Add(new CampaignTarget
            {
                StockCardId = target.StockCardId,
                CategoryId = target.CategoryId
            });
        }

        await _context.SaveChangesAsync(cancellationToken);

        var saved = await _context.Campaigns.AsNoTracking()
            .Include(item => item.Targets).ThenInclude(target => target.StockCard)
            .Include(item => item.Targets).ThenInclude(target => target.Category)
            .SingleAsync(item => item.Id == campaign.Id, cancellationToken);
        return GetCampaignsQueryHandler.Map(saved);
    }
}
