using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Marketplace.Commands.UpsertMarketplaceMapping;

[Authorize(Roles = RoleSets.Channels)]
public record UpsertMarketplaceMappingCommand : IRequest<int>
{
    public int StockCardId { get; init; }

    public SalesChannel Channel { get; init; }

    public string? ExternalSku { get; init; }

    public string ExternalBarcode { get; init; } = string.Empty;
}

public class UpsertMarketplaceMappingCommandValidator : AbstractValidator<UpsertMarketplaceMappingCommand>
{
    public UpsertMarketplaceMappingCommandValidator()
    {
        RuleFor(command => command.StockCardId).GreaterThan(0);
        RuleFor(command => command.Channel)
            .Must(channel => channel is SalesChannel.Trendyol or SalesChannel.Hepsiburada or SalesChannel.Ciceksepeti or SalesChannel.B2C)
            .WithMessage("Eşleme mağaza kanalına yazılmaz.");
        RuleFor(command => command.ExternalBarcode)
            .NotEmpty()
            .WithMessage("Pazaryeri barkodu zorunludur.")
            .MaximumLength(64);
        RuleFor(command => command.ExternalSku).MaximumLength(64);
    }
}

public class UpsertMarketplaceMappingCommandHandler : IRequestHandler<UpsertMarketplaceMappingCommand, int>
{
    private readonly IApplicationDbContext _context;

    public UpsertMarketplaceMappingCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(UpsertMarketplaceMappingCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var barcode = request.ExternalBarcode.Trim();
        var card = await _context.StockCards
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == request.StockCardId && item.CompanyId == companyId, cancellationToken);
        if (card is null)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.StockCardId), "Ürün bulunamadı.")]);
        }

        var taken = await _context.MarketplaceProductMappings
            .AnyAsync(item => item.Channel == request.Channel
                && item.ExternalBarcode == barcode
                && item.StockCardId != card.Id, cancellationToken);
        if (taken)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.ExternalBarcode), "Bu barkod başka bir ürüne bağlı.")]);
        }

        var mapping = await _context.MarketplaceProductMappings
            .SingleOrDefaultAsync(item => item.CompanyId == companyId
                && item.StockCardId == card.Id
                && item.Channel == request.Channel, cancellationToken);

        if (mapping is null)
        {
            mapping = new MarketplaceProductMapping
            {
                CompanyId = companyId,
                StockCardId = card.Id,
                Channel = request.Channel,
                SyncStatus = MarketplaceSyncStatus.Queued
            };
            _context.MarketplaceProductMappings.Add(mapping);
        }

        mapping.ExternalSku = string.IsNullOrWhiteSpace(request.ExternalSku) ? null : request.ExternalSku.Trim();
        mapping.ExternalBarcode = barcode;
        await _context.SaveChangesAsync(cancellationToken);
        return mapping.Id;
    }
}
