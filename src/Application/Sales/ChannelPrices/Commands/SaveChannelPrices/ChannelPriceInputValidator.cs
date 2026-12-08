namespace Tasko.Application.Sales.ChannelPrices.Commands.SaveChannelPrices;

public class ChannelPriceInputValidator : AbstractValidator<ChannelPriceInput>
{
    public ChannelPriceInputValidator()
    {
        RuleFor(item => item.Channel)
            .IsInEnum()
            .WithMessage("Kanal zorunludur.");
        RuleFor(item => item.SalePrice)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Satış fiyatı negatif olamaz.");
        RuleFor(item => item.VatRate)
            .Must(rate => rate is 1m or 10m or 20m)
            .WithMessage("KDV oranı %1, %10 veya %20 olmalı.");
        RuleFor(item => item.CommissionRate)
            .InclusiveBetween(0, 100)
            .WithMessage("Komisyon oranı 0 ile 100 arasında olmalı.");
        RuleFor(item => item.OutgoingShippingCost)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Gidiş kargo negatif olamaz.");
        RuleFor(item => item.ReturnShippingCost)
            .GreaterThanOrEqualTo(0)
            .WithMessage("İade kargosu negatif olamaz.");
        RuleFor(item => item.ExtraLogisticsFee)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Ek lojistik bedeli negatif olamaz.");
        RuleFor(item => item.PackagingCost)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Paketleme gideri negatif olamaz.");
        RuleFor(item => item.PlatformServiceFee)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Platform hizmet bedeli negatif olamaz.");
        RuleFor(item => item.WithholdingTaxRate)
            .InclusiveBetween(0, 100)
            .WithMessage("Stopaj oranı 0 ile 100 arasında olmalı.");
        RuleFor(item => item.AdCostRate)
            .InclusiveBetween(0, 100)
            .WithMessage("Reklam payı 0 ile 100 arasında olmalı.");
        RuleFor(item => item.EstimatedReturnRate)
            .InclusiveBetween(0, 100)
            .WithMessage("İade oranı 0 ile 100 arasında olmalı.");
        RuleFor(item => item.DamageLossRate)
            .InclusiveBetween(0, 100)
            .WithMessage("Kırılma oranı 0 ile 100 arasında olmalı.");
    }
}
