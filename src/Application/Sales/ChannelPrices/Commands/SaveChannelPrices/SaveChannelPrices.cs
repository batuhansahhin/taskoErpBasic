using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Sales;

namespace Tasko.Application.Sales.ChannelPrices.Commands.SaveChannelPrices;

[Authorize(Roles = RoleSets.Channels)]
public record SaveChannelPricesCommand : IRequest
{
    public int StockCardId { get; init; }

    public List<ChannelPriceInput> Channels { get; init; } = [];
}

public record ChannelPriceInput
{
    public SalesChannel Channel { get; init; }

    public decimal SalePrice { get; init; }

    public decimal VatRate { get; init; }

    public decimal CommissionRate { get; init; }

    public decimal OutgoingShippingCost { get; init; }

    public decimal ReturnShippingCost { get; init; }

    public decimal ExtraLogisticsFee { get; init; }

    public decimal PackagingCost { get; init; }

    public decimal PlatformServiceFee { get; init; }

    public decimal WithholdingTaxRate { get; init; }

    public decimal AdCostRate { get; init; }

    public decimal EstimatedReturnRate { get; init; }

    public decimal DamageLossRate { get; init; }

    public bool IsActive { get; init; } = true;

    public NetProfitRequest ToRequest(decimal unitCost) => new(
        SalePrice,
        unitCost,
        VatRate,
        CommissionRate,
        OutgoingShippingCost,
        ReturnShippingCost,
        ExtraLogisticsFee,
        PackagingCost,
        PlatformServiceFee,
        WithholdingTaxRate,
        AdCostRate,
        EstimatedReturnRate,
        DamageLossRate);
}

public class SaveChannelPricesCommandHandler : IRequestHandler<SaveChannelPricesCommand>
{
    private readonly IApplicationDbContext _context;

    public SaveChannelPricesCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(SaveChannelPricesCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var card = await _context.StockCards
            .SingleOrDefaultAsync(item => item.Id == request.StockCardId && item.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.StockCardId, card);

        await _context.ExecuteInTransactionAsync(async ct =>
        {
            var existing = await _context.ProductChannelPrices
                .Where(price => price.StockCardId == card.Id)
                .ToListAsync(ct);

            foreach (var input in request.Channels)
            {
                var row = existing.SingleOrDefault(price => price.Channel == input.Channel);
                if (row is null)
                {
                    row = new ProductChannelPrice
                    {
                        CompanyId = companyId,
                        StockCardId = card.Id,
                        Channel = input.Channel
                    };
                    _context.ProductChannelPrices.Add(row);
                }

                if (input.Channel == SalesChannel.Store)
                {
                    // Mağaza satış fiyatının kaynağı stok kartıdır; satır yalnız kâr parametrelerini tutar.
                    card.StorePrice = input.SalePrice;
                }

                row.SalePrice = input.Channel == SalesChannel.Store ? 0m : input.SalePrice;
                row.VatRate = input.VatRate;
                row.CommissionRate = input.CommissionRate;
                row.OutgoingShippingCost = input.OutgoingShippingCost;
                row.ReturnShippingCost = input.ReturnShippingCost;
                row.ExtraLogisticsFee = input.ExtraLogisticsFee;
                row.PackagingCost = input.PackagingCost;
                row.PlatformServiceFee = input.PlatformServiceFee;
                row.WithholdingTaxRate = input.WithholdingTaxRate;
                row.AdCostRate = input.AdCostRate;
                row.EstimatedReturnRate = input.EstimatedReturnRate;
                row.DamageLossRate = input.DamageLossRate;
                row.IsActive = input.IsActive;
            }

            await _context.SaveChangesAsync(ct);
        }, cancellationToken);
    }
}
