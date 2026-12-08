using Tasko.Application.Common.Security;
using Tasko.Application.Sales.ChannelPrices.Commands.SaveChannelPrices;
using Tasko.Application.Sales.ChannelPrices.Queries.GetChannelPrices;
using Tasko.Domain.Sales;

namespace Tasko.Application.Sales.ChannelPrices.Commands.PreviewChannelPrices;

[Authorize(Roles = RoleSets.Channels)]
public record PreviewChannelPricesCommand : IRequest<IReadOnlyList<ChannelPriceRowDto>>
{
    public decimal UnitCost { get; init; }

    public List<ChannelPriceInput> Channels { get; init; } = [];
}

public class PreviewChannelPricesCommandHandler : IRequestHandler<PreviewChannelPricesCommand, IReadOnlyList<ChannelPriceRowDto>>
{
    public Task<IReadOnlyList<ChannelPriceRowDto>> Handle(PreviewChannelPricesCommand request, CancellationToken cancellationToken)
    {
        IReadOnlyList<ChannelPriceRowDto> rows = request.Channels.Select(channel =>
        {
            var profit = NetProfitCalculator.Calculate(channel.ToRequest(request.UnitCost));
            return new ChannelPriceRowDto
            {
                Channel = channel.Channel,
                SalePrice = channel.SalePrice,
                VatRate = channel.VatRate,
                CommissionRate = channel.CommissionRate,
                OutgoingShippingCost = channel.OutgoingShippingCost,
                ReturnShippingCost = channel.ReturnShippingCost,
                ExtraLogisticsFee = channel.ExtraLogisticsFee,
                PackagingCost = channel.PackagingCost,
                PlatformServiceFee = channel.PlatformServiceFee,
                WithholdingTaxRate = channel.WithholdingTaxRate,
                AdCostRate = channel.AdCostRate,
                EstimatedReturnRate = channel.EstimatedReturnRate,
                DamageLossRate = channel.DamageLossRate,
                IsActive = channel.IsActive,
                CommissionAmount = profit.CommissionAmount,
                ServiceVat = profit.ServiceVat,
                Withholding = profit.Withholding,
                AdCost = profit.AdCost,
                ChannelDeduction = profit.ChannelDeduction,
                ReturnRisk = profit.ReturnRisk,
                ReturnCostCredit = profit.ReturnCostCredit,
                DamageCost = profit.DamageCost,
                NetVat = profit.NetVat,
                NetProfit = profit.NetProfit,
                MarginPercent = profit.MarginPercent
            };
        }).ToList();

        return Task.FromResult(rows);
    }
}
