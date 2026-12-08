using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.ChannelPrices;

public static class ChannelPriceRows
{
    public static readonly SalesChannel[] Order =
    [
        SalesChannel.Store,
        SalesChannel.Trendyol,
        SalesChannel.Hepsiburada,
        SalesChannel.Ciceksepeti
    ];

    public static decimal DefaultWithholding(SalesChannel channel) => channel == SalesChannel.Store ? 0m : 1m;
}
