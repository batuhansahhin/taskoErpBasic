using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Sales.ChannelPrices.Commands.SaveChannelPrices;
using Tasko.Application.Sales.Storefront.Commands.CheckoutStorefront;
using Tasko.Application.Sales.Storefront.Commands.RegisterStorefrontCustomer;
using Tasko.Application.Sales.Storefront.Commands.SaveStorefrontCustomerAddress;
using Tasko.Application.Sales.Storefront.Commands.UpdateB2CSettings;
using Tasko.Application.Sales.Storefront.Queries.GetStorefrontAccountOrders;
using Tasko.Application.Sales.Storefront.Queries.GetStorefrontAccountProfile;
using Tasko.Domain.Enums;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Tasko.ApiTests;

public class StorefrontCustomerApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task CustomerCanRegisterAddAddressCheckoutAndSeeOrdersWhileTokenIsBlockedFromErp()
    {
        using var admin = await LoginErpAsync();
        var lookups = await admin.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var card = lookups!.StockCards.Single(item => item.Code == "000-0001");
        await Receive(admin, lookups.Warehouses[0].Id, card.Id, 3m, 10m);
        await Publish(admin, card.Id, "uye-vitrin");
        (await admin.PutAsJsonAsync($"/api/products/{card.Id}/channel-prices", new SaveChannelPricesCommand
        {
            Channels =
            [
                new ChannelPriceInput { Channel = SalesChannel.Store, SalePrice = 80m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Trendyol, SalePrice = 90m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Hepsiburada, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Ciceksepeti, VatRate = 20m }
            ]
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await admin.PutAsJsonAsync("/api/B2CAdmin/settings", new UpdateB2CSettingsCommand
        {
            HideUncategorizedProducts = false,
            HideOutOfStockProducts = true
        })).StatusCode.ShouldBe(HttpStatusCode.OK);

        using var customer = _factory.CreateClient();
        var registered = await customer.PostAsJsonAsync("/api/storefront/auth/register", new RegisterStorefrontCustomerCommand
        {
            FullName = "Vitrin Üye",
            Email = "uye@example.com",
            Phone = "5551112233",
            Password = "Sifre123!"
        });
        registered.StatusCode.ShouldBe(HttpStatusCode.OK, await registered.Content.ReadAsStringAsync());
        var auth = await registered.Content.ReadFromJsonAsync<StorefrontAuthDto>();
        auth!.AccessToken.ShouldNotBeNullOrWhiteSpace();
        customer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

        var erpBlocked = await customer.GetAsync("/api/B2CAdmin/orders");
        erpBlocked.StatusCode.ShouldBeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);
        var stockBlocked = await customer.GetAsync("/api/StockCards");
        stockBlocked.StatusCode.ShouldBeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);

        var addressCreated = await customer.PostAsJsonAsync("/api/storefront/account/addresses", new SaveStorefrontCustomerAddressCommand
        {
            Title = "Ev",
            RecipientName = "Vitrin Üye",
            Phone = "5551112233",
            City = "Kocaeli",
            District = "İzmit",
            FullAddress = "Demo sokak 1",
            IsDefault = true
        });
        addressCreated.StatusCode.ShouldBe(HttpStatusCode.Created, await addressCreated.Content.ReadAsStringAsync());
        var address = await addressCreated.Content.ReadFromJsonAsync<StorefrontCustomerAddressDto>();

        var profile = await customer.GetFromJsonAsync<StorefrontAccountProfileDto>("/api/storefront/account/profile");
        profile!.Email.ShouldBe("uye@example.com");

        var checkout = await customer.PostAsJsonAsync("/api/storefront/checkout", new CheckoutStorefrontCommand
        {
            AddressId = address!.Id,
            PaymentMethod = "Kapıda Ödeme",
            Lines = [new StorefrontCheckoutLine { Slug = "uye-vitrin", Quantity = 1m }]
        });
        checkout.StatusCode.ShouldBe(HttpStatusCode.Created, await checkout.Content.ReadAsStringAsync());

        var orders = await customer.GetFromJsonAsync<List<StorefrontAccountOrderDto>>("/api/storefront/account/orders");
        orders!.Count.ShouldBe(1);
        orders[0].Lines.ShouldContain(line => line.Slug == "uye-vitrin");
        orders[0].CanCancel.ShouldBeTrue();

        var login = await customer.PostAsJsonAsync("/api/storefront/auth/login", new
        {
            email = "uye@example.com",
            password = "Sifre123!"
        });
        login.StatusCode.ShouldBe(HttpStatusCode.OK, await login.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task CustomerCanMergeAddAndRemoveFavorites()
    {
        using var admin = await LoginErpAsync();
        var lookups = await admin.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var card = lookups!.StockCards.Single(item => item.Code == "000-0001");
        await Receive(admin, lookups.Warehouses[0].Id, card.Id, 2m, 10m);
        await Publish(admin, card.Id, "favori-urun");
        (await admin.PutAsJsonAsync($"/api/products/{card.Id}/channel-prices", new SaveChannelPricesCommand
        {
            Channels =
            [
                new ChannelPriceInput { Channel = SalesChannel.Store, SalePrice = 55m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Trendyol, SalePrice = 60m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Hepsiburada, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Ciceksepeti, VatRate = 20m }
            ]
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await admin.PutAsJsonAsync("/api/B2CAdmin/settings", new UpdateB2CSettingsCommand
        {
            HideUncategorizedProducts = false,
            HideOutOfStockProducts = false
        })).StatusCode.ShouldBe(HttpStatusCode.OK);

        using var customer = _factory.CreateClient();
        var registered = await customer.PostAsJsonAsync("/api/storefront/auth/register", new RegisterStorefrontCustomerCommand
        {
            FullName = "Favori Üye",
            Email = "favori@example.com",
            Phone = "5559998877",
            Password = "Sifre123!"
        });
        registered.StatusCode.ShouldBe(HttpStatusCode.OK, await registered.Content.ReadAsStringAsync());
        var auth = await registered.Content.ReadFromJsonAsync<StorefrontAuthDto>();
        customer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        var merged = await customer.PostAsJsonAsync("/api/storefront/account/favorites/merge", new { slugs = new[] { "favori-urun" } });
        merged.StatusCode.ShouldBe(HttpStatusCode.OK, await merged.Content.ReadAsStringAsync());
        var afterMerge = await merged.Content.ReadFromJsonAsync<List<Tasko.Application.Sales.Storefront.Queries.GetStorefrontCatalog.StorefrontProductDto>>();
        afterMerge!.ShouldContain(item => item.Slug == "favori-urun");

        var listed = await customer.GetFromJsonAsync<List<Tasko.Application.Sales.Storefront.Queries.GetStorefrontCatalog.StorefrontProductDto>>("/api/storefront/account/favorites");
        listed!.Count.ShouldBe(1);

        var removed = await customer.DeleteAsync("/api/storefront/account/favorites/favori-urun");
        removed.StatusCode.ShouldBe(HttpStatusCode.OK, await removed.Content.ReadAsStringAsync());
        var afterRemove = await removed.Content.ReadFromJsonAsync<List<Tasko.Application.Sales.Storefront.Queries.GetStorefrontCatalog.StorefrontProductDto>>();
        afterRemove!.ShouldBeEmpty();

        var added = await customer.PostAsJsonAsync("/api/storefront/account/favorites", new { slug = "favori-urun" });
        added.StatusCode.ShouldBe(HttpStatusCode.OK, await added.Content.ReadAsStringAsync());
        var afterAdd = await added.Content.ReadFromJsonAsync<List<Tasko.Application.Sales.Storefront.Queries.GetStorefrontCatalog.StorefrontProductDto>>();
        afterAdd!.ShouldContain(item => item.Slug == "favori-urun");
    }

    [Test]
    public async Task CustomerCanRequestReturnAfterShipmentAndAdminCanResolveIt()
    {
        using var admin = await LoginErpAsync();
        var lookups = await admin.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var card = lookups!.StockCards.Single(item => item.Code == "000-0001");
        await Receive(admin, lookups.Warehouses[0].Id, card.Id, 2m, 10m);
        await Publish(admin, card.Id, "iade-vitrin");
        (await admin.PutAsJsonAsync($"/api/products/{card.Id}/channel-prices", new SaveChannelPricesCommand
        {
            Channels =
            [
                new ChannelPriceInput { Channel = SalesChannel.Store, SalePrice = 40m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Trendyol, SalePrice = 45m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Hepsiburada, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Ciceksepeti, VatRate = 20m }
            ]
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await admin.PutAsJsonAsync("/api/B2CAdmin/settings", new UpdateB2CSettingsCommand
        {
            HideUncategorizedProducts = false,
            HideOutOfStockProducts = false
        })).StatusCode.ShouldBe(HttpStatusCode.OK);

        using var customer = _factory.CreateClient();
        var registered = await customer.PostAsJsonAsync("/api/storefront/auth/register", new RegisterStorefrontCustomerCommand
        {
            FullName = "İade Üye",
            Email = "iade@example.com",
            Phone = "5554443322",
            Password = "Sifre123!"
        });
        registered.StatusCode.ShouldBe(HttpStatusCode.OK, await registered.Content.ReadAsStringAsync());
        var auth = await registered.Content.ReadFromJsonAsync<StorefrontAuthDto>();
        customer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        var addressCreated = await customer.PostAsJsonAsync("/api/storefront/account/addresses", new SaveStorefrontCustomerAddressCommand
        {
            Title = "Ev",
            RecipientName = "İade Üye",
            Phone = "5554443322",
            City = "İstanbul",
            District = "Kadıköy",
            FullAddress = "Demo cadde 2",
            IsDefault = true
        });
        addressCreated.StatusCode.ShouldBe(HttpStatusCode.Created, await addressCreated.Content.ReadAsStringAsync());
        var address = await addressCreated.Content.ReadFromJsonAsync<StorefrontCustomerAddressDto>();

        var checkout = await customer.PostAsJsonAsync("/api/storefront/checkout", new CheckoutStorefrontCommand
        {
            AddressId = address!.Id,
            PaymentMethod = "Kapıda Ödeme",
            Lines = [new StorefrontCheckoutLine { Slug = "iade-vitrin", Quantity = 1m }]
        });
        checkout.StatusCode.ShouldBe(HttpStatusCode.Created, await checkout.Content.ReadAsStringAsync());
        var orders = await customer.GetFromJsonAsync<List<StorefrontAccountOrderDto>>("/api/storefront/account/orders");
        orders!.Count.ShouldBe(1);
        orders[0].Stages.ShouldNotBeEmpty();
        orders[0].CanRequestReturn.ShouldBeFalse();

        var orderId = orders[0].Id;
        var shipped = await admin.PatchAsJsonAsync($"/api/MarketplaceOrders/{orderId}/status", new { status = "Shipped", cargoTrackingCode = "TRK123" });
        shipped.StatusCode.ShouldBe(HttpStatusCode.NoContent, await shipped.Content.ReadAsStringAsync());

        var returned = await customer.PostAsJsonAsync($"/api/storefront/account/orders/{orderId}/return", new { note = "Yanlış beden" });
        returned.StatusCode.ShouldBe(HttpStatusCode.OK, await returned.Content.ReadAsStringAsync());
        var afterReturn = await returned.Content.ReadFromJsonAsync<StorefrontAccountOrderDto>();
        afterReturn!.ReturnRequested.ShouldBeTrue();
        afterReturn.ReturnRequestNote.ShouldBe("Yanlış beden");

        var adminOrders = await admin.GetFromJsonAsync<List<Tasko.Application.Sales.Storefront.Queries.GetB2COrders.B2COrderDto>>("/api/B2CAdmin/orders");
        adminOrders!.ShouldContain(item => item.Id == orderId && item.ReturnRequested);

        var resolved = await admin.PostAsync($"/api/B2CAdmin/orders/{orderId}/return-resolve", content: null);
        resolved.StatusCode.ShouldBe(HttpStatusCode.OK, await resolved.Content.ReadAsStringAsync());
        var resolvedOrder = await resolved.Content.ReadFromJsonAsync<Tasko.Application.Sales.Storefront.Queries.GetB2COrders.B2COrderDto>();
        resolvedOrder!.ReturnRequested.ShouldBeFalse();
    }

    private async Task Publish(HttpClient client, int stockCardId, string slug)
    {
        var detail = await client.GetFromJsonAsync<Tasko.Application.Inventory.StockCards.Queries.GetStockCardDetail.StockCardDetailDto>($"/api/StockCards/{stockCardId}");
        var published = await client.PutAsJsonAsync($"/api/StockCards/{stockCardId}", new Tasko.Application.Inventory.StockCards.Commands.UpdateStockCard.UpdateStockCardCommand
        {
            Name = detail!.Name,
            Barcode = detail.Barcode,
            ExtraBarcodes = detail.ExtraBarcodes.ToList(),
            ParentProductId = detail.ParentProductId,
            Color = detail.Color,
            Size = detail.Size,
            IsBundle = detail.IsBundle,
            Components = detail.Components.Select(item => new Tasko.Application.Inventory.StockCards.Commands.CreateStockCard.BundleComponentInput
            {
                StockCardId = item.StockCardId,
                Quantity = item.Quantity
            }).ToList(),
            CardType = detail.CardType,
            UnitCode = detail.UnitCode,
            CanPurchase = detail.CanPurchase,
            CanSell = detail.CanSell,
            PurchaseVatRate = detail.VatRate,
            SalesVatRate = detail.VatRate,
            CriticalStockLevel = detail.CriticalStockLevel,
            PreferredSupplierId = detail.PreferredSupplierId,
            SupplierProductCode = detail.SupplierProductCode,
            IsActive = detail.IsActive,
            Slug = slug,
            WebDescription = "Vitrin açıklaması",
            IsPublishedOnB2C = true
        });
        published.StatusCode.ShouldBe(HttpStatusCode.NoContent, await published.Content.ReadAsStringAsync());
    }

    private static async Task Receive(HttpClient client, int warehouseId, int stockCardId, decimal quantity, decimal unitCost)
    {
        var received = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = DateOnly.FromDateTime(DateTime.UtcNow),
            WarehouseId = warehouseId,
            Lines =
            [
                new Tasko.Application.Inventory.StockEntries.StockEntryLineInput
                {
                    StockCardId = stockCardId,
                    Quantity = quantity,
                    UnitCost = unitCost
                }
            ]
        });
        received.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = await received.Content.ReadFromJsonAsync<int>();
        (await client.PostAsync($"/api/StockEntries/{id}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private async Task<HttpClient> LoginErpAsync()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            HandleCookies = true,
            AllowAutoRedirect = false
        });
        var response = await client.PostAsJsonAsync(
            "/api/Users/login?useCookies=true",
            new { email = "administrator@localhost", password = "Administrator1!" });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return client;
    }
}
