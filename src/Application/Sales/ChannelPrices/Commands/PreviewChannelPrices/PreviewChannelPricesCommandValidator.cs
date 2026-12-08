using Tasko.Application.Sales.ChannelPrices;
using Tasko.Application.Sales.ChannelPrices.Commands.SaveChannelPrices;

namespace Tasko.Application.Sales.ChannelPrices.Commands.PreviewChannelPrices;

public class PreviewChannelPricesCommandValidator : AbstractValidator<PreviewChannelPricesCommand>
{
    public PreviewChannelPricesCommandValidator()
    {
        RuleFor(v => v.UnitCost)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Alış maliyeti negatif olamaz.");

        RuleFor(v => v.Channels)
            .Must(channels => channels is not null
                && channels.Select(item => item.Channel).OrderBy(item => item).SequenceEqual(ChannelPriceRows.Order))
            .WithMessage("Dört kanal birlikte hesaplanır.");

        RuleForEach(v => v.Channels).SetValidator(new ChannelPriceInputValidator());
    }
}
