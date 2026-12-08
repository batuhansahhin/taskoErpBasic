using Tasko.Application.Inventory.StockCards.Commands.AttachStockCardBarcode;
using Tasko.Application.Inventory.StockCards.Commands.AddSalesPlace;
using Tasko.Application.Inventory.StockCards.Commands.AddStockCardPrice;
using Tasko.Application.Inventory.StockCards.Commands.AddSupplyPlace;
using Tasko.Application.Inventory.StockCards.Commands.CreateStockCard;
using Tasko.Application.Inventory.StockCards.Commands.UpdateStockCard;
using Tasko.Application.Sales.Storefront.Commands.SaveStorefrontPrice;
using Tasko.Application.Inventory.StockCards.Queries.GetBundleComponents;
using Tasko.Application.Inventory.StockCards.Queries.GetSalesPlaces;
using Tasko.Application.Inventory.StockCards.Queries.GetStockCardDetail;
using Tasko.Application.Inventory.StockCards.Queries.GetStockCardForm;
using Tasko.Application.Inventory.StockCards.Queries.GetStockCardPrices;
using Tasko.Application.Inventory.StockCards.Queries.GetStockCards;
using Tasko.Application.Inventory.StockCards.Queries.GetSupplyPlaces;
using Tasko.Domain.Enums;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tasko.Web.Endpoints;

public class StockCards : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.InventoryRead));

        groupBuilder.MapGet(GetStockCards);
        groupBuilder.MapGet(GetStockCardForm, "form");
        groupBuilder.MapGet(GetStockCardDetail, "{id:int}");
        groupBuilder.MapPut(UpdateStockCard, "{id:int}");
        groupBuilder.MapPut(SaveStorefrontPrice, "{id:int}/storefront-price");
        groupBuilder.MapGet(GetStockCardPrices, "{id}/prices");
        groupBuilder.MapGet(GetSupplyPlaces, "{id}/supply-places");
        groupBuilder.MapGet(GetSalesPlaces, "{id}/sales-places");
        groupBuilder.MapGet(GetBundleComponents, "{id}/components");
        groupBuilder.MapPost(CreateStockCard);
        groupBuilder.MapPost(AttachStockCardBarcode, "{id}/barcodes");
        groupBuilder.MapPost(AddStockCardPrice, "{id}/prices");
        groupBuilder.MapPost(AddSupplyPlace, "{id}/supply-places");
        groupBuilder.MapPost(AddSalesPlace, "{id}/sales-places");
    }

    [EndpointSummary("List stock cards")]
    [EndpointDescription("Returns the stock card list for the current company.")]
    public static async Task<Ok<IReadOnlyList<StockCardListItemDto>>> GetStockCards(ISender sender)
    {
        var items = await sender.Send(new GetStockCardsQuery());

        return TypedResults.Ok(items);
    }

    [EndpointSummary("Form defaults for a new stock card")]
    [EndpointDescription("Returns categories with the defaults copied onto a new card and the next card code.")]
    public static async Task<Ok<StockCardFormDto>> GetStockCardForm(ISender sender)
    {
        var form = await sender.Send(new GetStockCardFormQuery());

        return TypedResults.Ok(form);
    }

    public static async Task<Ok<StockCardDetailDto>> GetStockCardDetail(ISender sender, int id)
    {
        return TypedResults.Ok(await sender.Send(new GetStockCardDetailQuery(id)));
    }

    public static async Task<NoContent> UpdateStockCard(ISender sender, int id, UpdateStockCardCommand command)
    {
        await sender.Send(command with { StockCardId = id });
        return TypedResults.NoContent();
    }

    public static async Task<NoContent> SaveStorefrontPrice(ISender sender, int id, SaveStorefrontPriceCommand command)
    {
        await sender.Send(command with { StockCardId = id });
        return TypedResults.NoContent();
    }

    [EndpointSummary("Create a stock card")]
    [EndpointDescription("Creates a stock card. The code is the category code plus the next four-digit number.")]
    public static async Task<NoContent> AttachStockCardBarcode(ISender sender, int id, AttachStockCardBarcodeCommand command)
    {
        await sender.Send(command with { StockCardId = id });
        return TypedResults.NoContent();
    }

    public static async Task<Created<int>> CreateStockCard(ISender sender, CreateStockCardCommand command)
    {
        var id = await sender.Send(command);

        return TypedResults.Created($"/api/StockCards/{id}", id);
    }

    [EndpointSummary("List purchase or sales prices of a stock card")]
    [EndpointDescription("Returns price rows for one kind. Each row has currency, amount and a start date.")]
    public static async Task<Ok<IReadOnlyList<StockCardPriceDto>>> GetStockCardPrices(ISender sender, int id, PriceKind kind)
    {
        var items = await sender.Send(new GetStockCardPricesQuery(id, kind));

        return TypedResults.Ok(items);
    }

    [EndpointSummary("Add a purchase or sales price")]
    [EndpointDescription("Adds one price row to the stock card. Purchase and sales prices stay on separate tabs.")]
    public static async Task<Created<int>> AddStockCardPrice(ISender sender, int id, AddStockCardPriceCommand command)
    {
        var priceId = await sender.Send(command with { StockCardId = id });

        return TypedResults.Created($"/api/StockCards/{id}/prices/{priceId}", priceId);
    }

    public static async Task<Ok<IReadOnlyList<StockSupplyPlaceDto>>> GetSupplyPlaces(ISender sender, int id)
    {
        return TypedResults.Ok(await sender.Send(new GetSupplyPlacesQuery(id)));
    }

    public static async Task<Created<int>> AddSupplyPlace(ISender sender, int id, AddSupplyPlaceCommand command)
    {
        var placeId = await sender.Send(command with { StockCardId = id });
        return TypedResults.Created($"/api/StockCards/{id}/supply-places/{placeId}", placeId);
    }

    public static async Task<Ok<IReadOnlyList<StockSalesPlaceDto>>> GetSalesPlaces(ISender sender, int id)
    {
        return TypedResults.Ok(await sender.Send(new GetSalesPlacesQuery(id)));
    }

    public static async Task<Ok<IReadOnlyList<BundleComponentDto>>> GetBundleComponents(ISender sender, int id)
    {
        return TypedResults.Ok(await sender.Send(new GetBundleComponentsQuery(id)));
    }

    public static async Task<Created<int>> AddSalesPlace(ISender sender, int id, AddSalesPlaceCommand command)
    {
        var placeId = await sender.Send(command with { StockCardId = id });
        return TypedResults.Created($"/api/StockCards/{id}/sales-places/{placeId}", placeId);
    }
}
