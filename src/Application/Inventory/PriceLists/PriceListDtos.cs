using Tasko.Domain.Enums;

namespace Tasko.Application.Inventory.PriceLists;

public record PriceListSummaryDto(
    int Id,
    string Code,
    string Name,
    PriceKind Kind,
    string CurrencyCode,
    DateOnly? ValidFrom,
    DateOnly? ValidTo,
    bool IsActive,
    int ItemCount,
    string? Description);

public record PriceListItemDto(
    int Id,
    int StockCardId,
    string StockCardCode,
    string StockCardName,
    string UnitCode,
    decimal UnitPrice,
    decimal DiscountRate);

public record PriceListDetailDto(
    int Id,
    string Code,
    string Name,
    PriceKind Kind,
    string CurrencyCode,
    DateOnly? ValidFrom,
    DateOnly? ValidTo,
    bool IsActive,
    string? Description,
    IReadOnlyList<PriceListItemDto> Items);

public record PriceListItemInput
{
    public int StockCardId { get; init; }

    public decimal UnitPrice { get; init; }

    public decimal DiscountRate { get; init; }
}
