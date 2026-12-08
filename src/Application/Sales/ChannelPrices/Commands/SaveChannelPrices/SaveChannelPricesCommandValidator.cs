using Tasko.Application.Sales.ChannelPrices;

namespace Tasko.Application.Sales.ChannelPrices.Commands.SaveChannelPrices;

public class SaveChannelPricesCommandValidator : AbstractValidator<SaveChannelPricesCommand>
{
    public SaveChannelPricesCommandValidator()
    {
        RuleFor(v => v.StockCardId)
            .GreaterThan(0)
            .WithMessage("Ürün seçin.");

        RuleFor(v => v.Channels)
            .Must(BeTheFourChannels)
            .WithMessage("Mağaza, Trendyol, Hepsiburada ve Çiçeksepeti satırları birlikte kaydedilir.");

        RuleForEach(v => v.Channels).SetValidator(new ChannelPriceInputValidator());
    }

    private static bool BeTheFourChannels(List<ChannelPriceInput>? channels)
    {
        return channels is not null
            && channels.Select(item => item.Channel).OrderBy(item => item).SequenceEqual(ChannelPriceRows.Order);
    }
}
