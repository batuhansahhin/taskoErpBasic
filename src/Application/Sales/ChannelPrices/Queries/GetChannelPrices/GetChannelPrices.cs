using Tasko.Application.Common;
using Tasko.Application.Sales.ChannelPrices;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Application.Sales.ChannelPrices.Commands.SaveChannelPrices;
using Tasko.Domain.Sales;

namespace Tasko.Application.Sales.ChannelPrices.Queries.GetChannelPrices;

[Authorize(Roles = RoleSets.Channels)]
public record GetChannelPricesQuery(int StockCardId) : IRequest<ChannelPriceListDto>;

public class ChannelPriceListDto
{
    public int StockCardId { get; init; }

    public string Name { get; init; } = string.Empty;

    public bool IsBundle { get; init; }

    public decimal UnitCost { get; init; }

    public IReadOnlyList<ChannelPriceRowDto> Channels { get; init; } = [];
}

public class ChannelPriceRowDto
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

    public decimal CommissionAmount { get; init; }

    public decimal ServiceVat { get; init; }

    public decimal Withholding { get; init; }

    public decimal AdCost { get; init; }

    public decimal ChannelDeduction { get; init; }

    public decimal ReturnRisk { get; init; }

    public decimal ReturnCostCredit { get; init; }

    public decimal DamageCost { get; init; }

    public decimal NetVat { get; init; }

    public decimal NetProfit { get; init; }

    public decimal MarginPercent { get; init; }
}

public class GetChannelPricesQueryHandler : IRequestHandler<GetChannelPricesQuery, ChannelPriceListDto>
{
    private readonly IApplicationDbContext _context;

    public GetChannelPricesQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<ChannelPriceListDto> Handle(GetChannelPricesQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var card = await _context.StockCards.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == request.StockCardId && item.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.StockCardId, card);

        var unitCost = await UnitCostAsync(card, companyId, cancellationToken);
        var category = await _context.StockCategories.AsNoTracking()
            .SingleAsync(item => item.Id == card.CategoryId, cancellationToken);
        var saved = await _context.ProductChannelPrices.AsNoTracking()
            .Where(price => price.StockCardId == card.Id)
            .ToListAsync(cancellationToken);
        var defaultVat = card.SalesVatRate is 1m or 10m or 20m ? card.SalesVatRate : category.DefaultVatRate;

        var rows = ChannelPriceRows.Order.Select(channel =>
        {
            var price = saved.SingleOrDefault(item => item.Channel == channel);
            var input = new ChannelPriceInput
            {
                Channel = channel,
                SalePrice = channel == SalesChannel.Store ? card.StorePrice : price?.SalePrice ?? 0m,
                VatRate = price?.VatRate ?? defaultVat,
                CommissionRate = price?.CommissionRate ?? category.DefaultCommissionRate,
                OutgoingShippingCost = price?.OutgoingShippingCost ?? 0m,
                ReturnShippingCost = price?.ReturnShippingCost ?? 0m,
                ExtraLogisticsFee = price?.ExtraLogisticsFee ?? 0m,
                PackagingCost = price?.PackagingCost ?? category.DefaultPackagingCost,
                PlatformServiceFee = price?.PlatformServiceFee ?? 0m,
                WithholdingTaxRate = price?.WithholdingTaxRate ?? ChannelPriceRows.DefaultWithholding(channel),
                AdCostRate = price?.AdCostRate ?? 0m,
                EstimatedReturnRate = price?.EstimatedReturnRate ?? 0m,
                DamageLossRate = price?.DamageLossRate ?? 0m,
                IsActive = price?.IsActive ?? true
            };
            var profit = NetProfitCalculator.Calculate(input.ToRequest(unitCost));
            return new ChannelPriceRowDto
            {
                Channel = input.Channel,
                SalePrice = input.SalePrice,
                VatRate = input.VatRate,
                CommissionRate = input.CommissionRate,
                OutgoingShippingCost = input.OutgoingShippingCost,
                ReturnShippingCost = input.ReturnShippingCost,
                ExtraLogisticsFee = input.ExtraLogisticsFee,
                PackagingCost = input.PackagingCost,
                PlatformServiceFee = input.PlatformServiceFee,
                WithholdingTaxRate = input.WithholdingTaxRate,
                AdCostRate = input.AdCostRate,
                EstimatedReturnRate = input.EstimatedReturnRate,
                DamageLossRate = input.DamageLossRate,
                IsActive = input.IsActive,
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

        return new ChannelPriceListDto
        {
            StockCardId = card.Id,
            Name = card.Name,
            IsBundle = card.IsBundle,
            UnitCost = unitCost,
            Channels = rows
        };
    }

    private async Task<decimal> UnitCostAsync(StockCard card, int companyId, CancellationToken cancellationToken)
    {
        var warehouseId = await _context.Warehouses.AsNoTracking()
            .Where(item => item.CompanyId == companyId)
            .OrderBy(item => item.Code)
            .Select(item => (int?)item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        // Stok maliyeti yoksa (hiç giriş olmamış kart) kartın alış fiyatı kullanılır; fiyat iki kez girilmez.
        if (!card.IsBundle)
        {
            var average = warehouseId is null ? null : await _context.StockBalances.AsNoTracking()
                .Where(balance => balance.CompanyId == companyId
                    && balance.WarehouseId == warehouseId
                    && balance.StockCardId == card.Id)
                .Select(balance => (decimal?)balance.AverageUnitCost)
                .SingleOrDefaultAsync(cancellationToken);
            return average is > 0 ? average.Value : card.PurchasePrice;
        }

        var recipe = await _context.ProductBundleItems.AsNoTracking()
            .Where(item => item.BundleStockCardId == card.Id)
            .ToListAsync(cancellationToken);
        if (recipe.Count == 0)
        {
            return 0m;
        }

        var componentIds = recipe.Select(item => item.ComponentStockCardId).ToList();
        var costs = warehouseId is null ? [] : await _context.StockBalances.AsNoTracking()
            .Where(balance => balance.CompanyId == companyId
                && balance.WarehouseId == warehouseId
                && componentIds.Contains(balance.StockCardId))
            .ToDictionaryAsync(balance => balance.StockCardId, balance => balance.AverageUnitCost, cancellationToken);
        var purchasePrices = await _context.StockCards.AsNoTracking()
            .Where(item => componentIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, item => item.PurchasePrice, cancellationToken);

        return recipe.Sum(item =>
        {
            var cost = costs.GetValueOrDefault(item.ComponentStockCardId);
            return item.Quantity * (cost > 0 ? cost : purchasePrices.GetValueOrDefault(item.ComponentStockCardId));
        });
    }
}
