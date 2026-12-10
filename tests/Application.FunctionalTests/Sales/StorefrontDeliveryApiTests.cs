using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;
using Tasko.Application.Sales.Marketplace.Commands.SetMarketplaceOrderStatus;
using Tasko.Application.Sales.Marketplace.Queries.GetPackingLabels;
using Tasko.Application.Sales.Storefront.Carriers;
using Tasko.Application.Sales.Storefront.Commands.CompleteCardPayment;
using Tasko.Application.Sales.Storefront.Commands.SaveStorefrontPrice;
using Tasko.Application.Sales.Storefront.Queries.GetB2COrders;
using Tasko.Application.Sales.Storefront.Queries.GetStorefrontCatalog;
using Tasko.Application.Sales.Storefront.Queries.GetStorefrontShipping;
using Tasko.Application.Sales.Storefront.Queries.TrackStorefrontOrder;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

/// <summary>Sprint 7.7–7.8: taşıyıcı, teslimat şekli ve karttan beslenen katalog.</summary>
public partial class StorefrontApiTests
{
    private const string CarrierUrl = "/api/B2CAdmin/carriers";

    [Test]
    public async Task UnpaidCardOrderStaysOffPackingLabelsUntilPaid()
    {
        using var anon = _factory.CreateClient();
        var (orderId, token) = await PendingCardOrderAsync(anon);
        using var client = await LoginAsync();

        (await client.GetFromJsonAsync<List<PackingLabelDto>>("/api/packing-labels"))!.ShouldNotContain(label => label.Id == orderId);

        var paid = await anon.PostAsJsonAsync("/api/storefront/payments/complete", new CompleteCardPaymentCommand { Token = token, OrderId = orderId, Status = "success" });
        paid.StatusCode.ShouldBe(HttpStatusCode.OK, await paid.Content.ReadAsStringAsync());

        (await client.GetFromJsonAsync<List<PackingLabelDto>>("/api/packing-labels"))!.ShouldContain(label => label.Id == orderId);
    }

    [Test]
    public async Task CarriersAreChannelOnlyAndTheDefaultGoesOnCargoOrders()
    {
        using (var clerk = await _factory.LoginAsAsync("StockClerk"))
        {
            (await clerk.GetAsync(CarrierUrl)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await clerk.PostAsJsonAsync(CarrierUrl, new SaveCarrierCommand { Name = "Aras" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        using var client = await LoginAsync();
        var aras = await CreateCarrierAsync(client, new SaveCarrierCommand { Name = "Aras", TrackingUrlTemplate = "https://kargo.test/takip?no={kod}", IsDefault = true });
        var yurtici = await CreateCarrierAsync(client, new SaveCarrierCommand { Name = "Yurtiçi" });
        var passive = await CreateCarrierAsync(client, new SaveCarrierCommand { Name = "Pasif Kargo", IsActive = false });

        (await client.PostAsJsonAsync(CarrierUrl, new SaveCarrierCommand { Name = "Aras" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.PostAsJsonAsync(CarrierUrl, new SaveCarrierCommand { Name = "Linksiz", TrackingUrlTemplate = "https://kargo.test/takip" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.PostAsJsonAsync(CarrierUrl, new SaveCarrierCommand { Name = "Pasif Varsayılan", IsActive = false, IsDefault = true })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var moved = await client.PutAsJsonAsync($"{CarrierUrl}/{yurtici.Id}", new SaveCarrierCommand { Name = "Yurtiçi", IsDefault = true });
        moved.StatusCode.ShouldBe(HttpStatusCode.OK, await moved.Content.ReadAsStringAsync());
        var carriers = (await client.GetFromJsonAsync<List<CarrierDto>>(CarrierUrl))!;
        carriers.Single(item => item.IsDefault).Id.ShouldBe(yurtici.Id);

        await PricedProductAsync(client, "tasiyici-vitrin", 3m);
        await ShowUncategorized(client);
        using var anon = _factory.CreateClient();
        var sale = await anon.PostAsJsonAsync("/api/storefront/checkout", Checkout("tasiyici-vitrin", "5558889900", "Kapıda Ödeme", 1m));
        sale.StatusCode.ShouldBe(HttpStatusCode.Created, await sale.Content.ReadAsStringAsync());
        var order = (await sale.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>())!;

        var listed = (await client.GetFromJsonAsync<List<B2COrderDto>>("/api/B2CAdmin/orders"))!.Single(item => item.Id == order.Id);
        listed.DeliveryMethod.ShouldBe(DeliveryMethod.Cargo);
        listed.CarrierName.ShouldBe("Yurtiçi");

        (await client.PutAsJsonAsync($"/api/B2CAdmin/orders/{order.Id}/carrier", new { carrierId = passive.Id })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.PutAsJsonAsync($"/api/B2CAdmin/orders/{order.Id}/carrier", new { carrierId = aras.Id })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.PatchAsJsonAsync($"/api/MarketplaceOrders/{order.Id}/status", new SetMarketplaceOrderStatusCommand
        {
            Status = MarketplaceOrderStatus.Packed,
            CargoTrackingCode = "AB 12"
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var label = (await client.GetFromJsonAsync<List<PackingLabelDto>>("/api/packing-labels"))!.Single(item => item.Id == order.Id);
        label.CarrierName.ShouldBe("Aras");
        var tracked = await anon.PostAsJsonAsync("/api/storefront/track-order", new TrackStorefrontOrderQuery { OrderNumber = order.OrderNumber, Phone = "5558889900" });
        var tracking = (await tracked.Content.ReadFromJsonAsync<StorefrontOrderTrackingDto>())!;
        tracking.CarrierName.ShouldBe("Aras");
        tracking.TrackingUrl.ShouldBe("https://kargo.test/takip?no=AB%2012");
    }

    [Test]
    public async Task StorePickupHasNoShippingFeeNoCarrierAndNeedsTheSetting()
    {
        using var client = await LoginAsync();
        await CreateCarrierAsync(client, new SaveCarrierCommand { Name = "Aras", IsDefault = true });
        await PricedProductAsync(client, "teslim-vitrin", 3m);
        await ShowUncategorized(client, shippingFee: 25m, threshold: 500m);

        using var anon = _factory.CreateClient();
        var pickup = Checkout("teslim-vitrin", "5559990011", "Kapıda Ödeme", 1m) with { City = null, DeliveryMethod = DeliveryMethod.StorePickup };
        var closed = await anon.PostAsJsonAsync("/api/storefront/checkout", pickup);
        closed.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await closed.Content.ReadAsStringAsync()).ShouldContain("Mağazadan teslim");

        await ShowUncategorized(client, shippingFee: 25m, threshold: 500m, storePickup: true);
        (await anon.GetFromJsonAsync<StorefrontShippingDto>("/api/storefront/shipping"))!.StorePickupEnabled.ShouldBeTrue();
        var sale = await anon.PostAsJsonAsync("/api/storefront/checkout", pickup);
        sale.StatusCode.ShouldBe(HttpStatusCode.Created, await sale.Content.ReadAsStringAsync());
        var order = (await sale.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>())!;
        order.ShippingFee.ShouldBe(0m);
        order.Total.ShouldBe(80m);

        var listed = (await client.GetFromJsonAsync<List<B2COrderDto>>("/api/B2CAdmin/orders"))!.Single(item => item.Id == order.Id);
        listed.DeliveryMethod.ShouldBe(DeliveryMethod.StorePickup);
        listed.CarrierId.ShouldBeNull();
        var carrierId = (await client.GetFromJsonAsync<List<CarrierDto>>(CarrierUrl))!.Single().Id;
        (await client.PutAsJsonAsync($"/api/B2CAdmin/orders/{order.Id}/carrier", new { carrierId })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var cargo = await anon.PostAsJsonAsync("/api/storefront/checkout", Checkout("teslim-vitrin", "5559990011", "Kapıda Ödeme", 1m));
        (await cargo.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>())!.ShippingFee.ShouldBe(25m);
    }

    [Test]
    public async Task CatalogIsFedFromTheStockCard()
    {
        using var client = await LoginAsync();
        var (cardId, warehouseId) = await PricedProductAsync(client, "katalog-vitrin", 3m);
        await ShowUncategorized(client);
        int childId;
        int parentId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var child = db.StockCategories.Single(item => item.Code == "150.01");
            childId = child.Id;
            parentId = child.ParentId!.Value;
            var card = db.StockCards.Single(item => item.Id == cardId);
            card.CategoryId = childId;
            card.Barcode = "8690000000017";
            await db.SaveChangesAsync();
        }

        using var anon = _factory.CreateClient();
        var listed = (await anon.GetFromJsonAsync<List<StorefrontProductDto>>("/api/storefront/products"))!.Single(item => item.Slug == "katalog-vitrin");
        listed.Barcode.ShouldBe("8690000000017");
        listed.SalePrice.ShouldBe(80m);
        listed.Quantity.ShouldBe(3m);
        listed.CategoryId.ShouldBe(childId);

        var categories = (await anon.GetFromJsonAsync<List<StorefrontCategoryDto>>("/api/storefront/categories"))!;
        categories.Single(item => item.Id == childId).ParentId.ShouldBe(parentId);
        categories.Single(item => item.Id == parentId).ParentId.ShouldBeNull();

        (await client.PutAsJsonAsync($"/api/StockCards/{cardId}/storefront-price", new SaveStorefrontPriceCommand { SalePrice = 65m }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await Receive(client, warehouseId, cardId, 2m, 10m);
        var refreshed = (await anon.GetFromJsonAsync<List<StorefrontProductDto>>("/api/storefront/products"))!.Single(item => item.Slug == "katalog-vitrin");
        refreshed.SalePrice.ShouldBe(65m);
        refreshed.Quantity.ShouldBe(5m);
    }

    private static async Task<CarrierDto> CreateCarrierAsync(HttpClient client, SaveCarrierCommand command)
    {
        var response = await client.PostAsJsonAsync(CarrierUrl, command);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<CarrierDto>())!;
    }
}
