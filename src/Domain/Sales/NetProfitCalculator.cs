namespace Tasko.Domain.Sales;

public readonly record struct NetProfitRequest(
    decimal SalePrice,
    decimal UnitCost,
    decimal VatRate,
    decimal CommissionRate,
    decimal OutgoingShippingCost,
    decimal ReturnShippingCost,
    decimal ExtraLogisticsFee,
    decimal PackagingCost,
    decimal PlatformServiceFee,
    decimal WithholdingTaxRate,
    decimal AdCostRate,
    decimal EstimatedReturnRate,
    decimal DamageLossRate);

public readonly record struct NetProfitBreakdown(
    decimal CommissionAmount,
    decimal ServiceVat,
    decimal Withholding,
    decimal AdCost,
    decimal ChannelDeduction,
    decimal ReturnRisk,
    decimal ReturnCostCredit,
    decimal DamageCost,
    decimal NetVat,
    decimal NetProfit,
    decimal MarginPercent)
{
    public decimal SealedDeduction => ChannelDeduction + ReturnRisk;

    public NetProfitBreakdown ForQuantity(decimal quantity)
    {
        return this with
        {
            CommissionAmount = Round(CommissionAmount * quantity),
            ServiceVat = Round(ServiceVat * quantity),
            Withholding = Round(Withholding * quantity),
            AdCost = Round(AdCost * quantity),
            ChannelDeduction = Round(ChannelDeduction * quantity),
            ReturnRisk = Round(ReturnRisk * quantity),
            ReturnCostCredit = Round(ReturnCostCredit * quantity),
            DamageCost = Round(DamageCost * quantity),
            NetVat = Round(NetVat * quantity),
            NetProfit = Round(NetProfit * quantity)
        };
    }

    private static decimal Round(decimal value) => decimal.Round(value, 4, MidpointRounding.AwayFromZero);
}

public static class NetProfitCalculator
{
    public const decimal MarketplaceServiceVatPercent = 20m;

    public static NetProfitBreakdown Calculate(NetProfitRequest request)
    {
        var commission = Round(request.SalePrice * request.CommissionRate / 100m);
        var commissionVat = Round(commission * MarketplaceServiceVatPercent / 100m);
        var platformVat = Round(request.PlatformServiceFee * MarketplaceServiceVatPercent / 100m);
        var serviceVat = Round(commissionVat + platformVat);
        var salesVat = VatOf(request.SalePrice, request.VatRate);
        var purchaseVat = VatOf(request.UnitCost, request.VatRate);
        var netVat = Round(Math.Max(0m, salesVat - purchaseVat - serviceVat));
        var saleExVat = request.VatRate == 0m
            ? request.SalePrice
            : Round(request.SalePrice / (1m + request.VatRate / 100m));
        var withholding = Round(saleExVat * request.WithholdingTaxRate / 100m);
        var adCost = Round(request.SalePrice * request.AdCostRate / 100m);
        var channelDeduction = Round(
            commission + commissionVat
            + request.OutgoingShippingCost
            + request.ExtraLogisticsFee
            + request.PackagingCost
            + request.PlatformServiceFee + platformVat
            + withholding
            + adCost);
        var returnRisk = Round(
            (request.OutgoingShippingCost + request.ReturnShippingCost + request.ExtraLogisticsFee + request.PackagingCost)
            * request.EstimatedReturnRate / 100m);
        var returnCredit = Round(request.UnitCost * request.EstimatedReturnRate / 100m);
        var damage = Round(request.UnitCost * request.DamageLossRate / 100m);
        var netProfit = Round(request.SalePrice - request.UnitCost + returnCredit - damage - channelDeduction - returnRisk - netVat);
        var margin = request.SalePrice == 0m ? 0m : Round(netProfit / request.SalePrice * 100m);

        return new NetProfitBreakdown(
            commission,
            serviceVat,
            withholding,
            adCost,
            channelDeduction,
            returnRisk,
            returnCredit,
            damage,
            netVat,
            netProfit,
            margin);
    }

    /// <summary>
    /// Sprint 8.3: pazaryerinin hakedişten kestiği birim tutar = komisyon + komisyon KDV'si + giden kargo + ek lojistik
    /// + hizmet bedeli ve KDV'si + stopaj. Ambalaj ve reklam satıcının kendi masrafıdır, kesintiye girmez.
    /// </summary>
    public static decimal MarketplaceWithheld(NetProfitRequest request)
    {
        var breakdown = Calculate(request);
        return Round(breakdown.ChannelDeduction - request.PackagingCost - breakdown.AdCost);
    }

    public static decimal? SuggestSalePrice(NetProfitRequest request, decimal? targetNetProfit, decimal? targetMarginPercent)
    {
        if (targetNetProfit is null && targetMarginPercent is null)
        {
            return null;
        }

        bool Meets(decimal price)
        {
            var result = Calculate(request with { SalePrice = price });
            if (targetNetProfit is decimal profit && result.NetProfit < profit)
            {
                return false;
            }

            return targetMarginPercent is not decimal margin || result.MarginPercent >= margin;
        }

        if (Meets(0m))
        {
            return 0m;
        }

        var highKurus = 100L;
        const long maxKurus = 100_000_000;
        while (highKurus < maxKurus && !Meets(highKurus / 100m))
        {
            highKurus = Math.Min(maxKurus, highKurus * 2);
        }

        if (!Meets(highKurus / 100m))
        {
            return null;
        }

        var lowKurus = 0L;
        while (lowKurus + 1 < highKurus)
        {
            var mid = (lowKurus + highKurus) / 2;
            if (Meets(mid / 100m))
            {
                highKurus = mid;
            }
            else
            {
                lowKurus = mid;
            }
        }

        return highKurus / 100m;
    }

    public static decimal RoundUpToNinety(decimal price)
    {
        var kurus = decimal.Round(price, 2, MidpointRounding.AwayFromZero);
        var whole = decimal.Floor(kurus);
        var ninety = whole + 0.90m;
        return kurus <= ninety ? ninety : whole + 1.90m;
    }

    private static decimal VatOf(decimal gross, decimal vatRatePercent)
    {
        if (gross == 0m || vatRatePercent == 0m)
        {
            return 0m;
        }

        var vat = vatRatePercent / 100m;
        return Round(gross - gross / (1m + vat));
    }

    private static decimal Round(decimal value) => decimal.Round(value, 4, MidpointRounding.AwayFromZero);
}
