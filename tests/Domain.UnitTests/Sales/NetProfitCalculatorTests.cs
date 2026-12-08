using Tasko.Domain.Sales;
using NUnit.Framework;
using Shouldly;

namespace Tasko.Domain.UnitTests.Sales;

public class NetProfitCalculatorTests
{
    [Test]
    public void CommissionVatOffsetsOutputVatAndLeavesTheSetProfit()
    {
        var profit = NetProfitCalculator.Calculate(new NetProfitRequest(
            SalePrice: 149.90m,
            UnitCost: 35m,
            VatRate: 20m,
            CommissionRate: 21m,
            OutgoingShippingCost: 0m,
            ReturnShippingCost: 0m,
            ExtraLogisticsFee: 0m,
            PackagingCost: 0m,
            PlatformServiceFee: 0m,
            WithholdingTaxRate: 0m,
            AdCostRate: 0m,
            EstimatedReturnRate: 0m,
            DamageLossRate: 0m));

        profit.CommissionAmount.ShouldBe(31.4790m);
        profit.ServiceVat.ShouldBe(6.2958m);
        profit.NetVat.ShouldBe(12.8542m);
        profit.ChannelDeduction.ShouldBe(37.7748m);
        profit.NetProfit.ShouldBe(64.2710m);
        profit.MarginPercent.ShouldBe(42.8759m);
    }

    [Test]
    public void MarketplaceChargesKeepReturnShippingStopajAdsAndBreakage()
    {
        var profit = NetProfitCalculator.Calculate(new NetProfitRequest(
            SalePrice: 149.90m,
            UnitCost: 100m,
            VatRate: 20m,
            CommissionRate: 15m,
            OutgoingShippingCost: 35m,
            ReturnShippingCost: 35m,
            ExtraLogisticsFee: 0m,
            PackagingCost: 5m,
            PlatformServiceFee: 6.99m,
            WithholdingTaxRate: 1m,
            AdCostRate: 5m,
            EstimatedReturnRate: 10m,
            DamageLossRate: 2m));

        profit.Withholding.ShouldBe(1.2492m);
        profit.AdCost.ShouldBe(7.4950m);
        profit.ReturnRisk.ShouldBe(7.5000m);
        profit.ReturnCostCredit.ShouldBe(10m);
        profit.DamageCost.ShouldBe(2m);
        profit.ChannelDeduction.ShouldBe(84.1142m);
        profit.NetProfit.ShouldBe(-36.1358m);
    }

    [Test]
    public void SuggestsTheSmallestPriceThatClearsTheProfitTarget()
    {
        var request = new NetProfitRequest(0m, 10m, 20m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m);

        var price = NetProfitCalculator.SuggestSalePrice(request, 20m, null);

        price.ShouldBe(34m);
        NetProfitCalculator.SuggestSalePrice(request with { UnitCost = 0m }, 0m, null).ShouldBe(0m);
        NetProfitCalculator.Calculate(request with { SalePrice = price!.Value }).NetProfit.ShouldBeGreaterThanOrEqualTo(20m);
        NetProfitCalculator.Calculate(request with { SalePrice = price.Value - 0.01m }).NetProfit.ShouldBeLessThan(20m);
    }

    [Test]
    public void SuggestsAMarketplacePriceThatClearsMarginAfterChannelCharges()
    {
        var request = new NetProfitRequest(
            SalePrice: 0m,
            UnitCost: 100m,
            VatRate: 20m,
            CommissionRate: 15m,
            OutgoingShippingCost: 35m,
            ReturnShippingCost: 35m,
            ExtraLogisticsFee: 0m,
            PackagingCost: 5m,
            PlatformServiceFee: 6.99m,
            WithholdingTaxRate: 1m,
            AdCostRate: 5m,
            EstimatedReturnRate: 10m,
            DamageLossRate: 2m);

        var price = NetProfitCalculator.SuggestSalePrice(request, null, 15m);

        price.ShouldNotBeNull();
        var atPrice = NetProfitCalculator.Calculate(request with { SalePrice = price.Value });
        atPrice.MarginPercent.ShouldBeGreaterThanOrEqualTo(15m);
        NetProfitCalculator.Calculate(request with { SalePrice = price.Value - 0.01m }).MarginPercent.ShouldBeLessThan(15m);
    }

    [Test]
    public void RoundsASuggestedPriceUpToTheNextNinety()
    {
        NetProfitCalculator.RoundUpToNinety(149.01m).ShouldBe(149.90m);
        NetProfitCalculator.RoundUpToNinety(149.90m).ShouldBe(149.90m);
        NetProfitCalculator.RoundUpToNinety(149.91m).ShouldBe(150.90m);
    }
}
