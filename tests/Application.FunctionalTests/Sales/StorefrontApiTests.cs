using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Inventory.StockCards.Commands.UpdateStockCard;
using Tasko.Application.Sales.Marketplace.Commands.SetMarketplaceOrderStatus;
using Tasko.Application.Sales.Storefront.Commands.CancelStorefrontOrder;
using Tasko.Application.Sales.Storefront.Commands.SaveStorefrontPrice;
using Tasko.Application.Sales.Storefront.Queries.TrackStorefrontOrder;
using Tasko.Application.Inventory.StockCards.Queries.GetStockCardDetail;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Sales.ChannelPrices.Commands.SaveChannelPrices;
using Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;
using Tasko.Application.Sales.Storefront.Commands.CheckoutStorefront;
using Tasko.Application.Sales.Storefront.Commands.CompleteCardPayment;
using Tasko.Application.Sales.Storefront.Commands.CreateB2CCoupon;
using Tasko.Application.Sales.Storefront.Commands.UpdateB2CSettings;
using Tasko.Application.Sales.Marketplace.Queries.GetPackingLabels;
using Tasko.Application.Sales.Storefront.Queries.GetB2COrders;
using Tasko.Application.Sales.Storefront.Queries.GetStorefrontCatalog;
using Tasko.Application.Finance.BankAccounts;
using Tasko.Application.Finance.Banks;
using Tasko.Application.Sales.ChannelSales;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

public partial class StorefrontApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task PublishedProductIsListedAndCheckoutEmptiesTheBalance()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var card = lookups.StockCards[0];
        var hidden = lookups.StockCards[1];

        await Receive(client, warehouseId, card.Id, 2m, 10m);
        (await client.PutAsJsonAsync($"/api/products/{card.Id}/channel-prices", new SaveChannelPricesCommand
        {
            Channels =
            [
                new ChannelPriceInput { Channel = SalesChannel.Store, SalePrice = 80m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Trendyol, SalePrice = 90m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Hepsiburada, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Ciceksepeti, VatRate = 20m }
            ]
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var detail = await client.GetFromJsonAsync<StockCardDetailDto>($"/api/StockCards/{card.Id}");
        var published = await client.PutAsJsonAsync($"/api/StockCards/{card.Id}", new UpdateStockCardCommand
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
            PurchasePrice = detail.PurchasePrice,
            StorePrice = detail.StorePrice,
            WebPrice = detail.WebPrice,
            Slug = "demo-vitrin",
            WebDescription = "Vitrin açıklaması",
            IsPublishedOnB2C = true
        });
        published.StatusCode.ShouldBe(HttpStatusCode.NoContent, await published.Content.ReadAsStringAsync());
        await ShowUncategorized(client);

        decimal onHand;
        long rowVersion;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var balance = db.StockBalances.Single(item => item.StockCardId == card.Id && item.WarehouseId == warehouseId);
            onHand = balance.Quantity;
            rowVersion = balance.RowVersion;
        }

        using var anon = _factory.CreateClient();
        var categories = await anon.GetFromJsonAsync<List<StorefrontCategoryDto>>("/api/storefront/categories");
        categories!.ShouldContain(item => item.Id == detail.CategoryId);
        var catalog = (await anon.GetFromJsonAsync<List<StorefrontProductDto>>("/api/storefront/products"))!;
        var listed = catalog.Single(item => item.Slug == "demo-vitrin");
        listed.SalePrice.ShouldBe(80m);
        listed.Quantity.ShouldBe(onHand);
        catalog.ShouldNotContain(item => item.Id == hidden.Id);

        var page = await anon.GetFromJsonAsync<StorefrontProductDetailDto>("/api/storefront/products/demo-vitrin");
        page!.WebDescription.ShouldBe("Vitrin açıklaması");
        page.Variants.ShouldNotBeNull();

        var sale = await anon.PostAsJsonAsync("/api/storefront/checkout", new CheckoutStorefrontCommand
        {
            CustomerName = "Ayşe Yılmaz",
            Phone = "5550000000",
            City = "Kocaeli",
            District = "İzmit",
            Address = "Demo sokak 1",
            Lines = [new StorefrontCheckoutLine { Slug = "demo-vitrin", Quantity = onHand }]
        });
        sale.StatusCode.ShouldBe(HttpStatusCode.Created, await sale.Content.ReadAsStringAsync());
        var created = await sale.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>();
        created!.DocumentNo.ShouldStartWith("PZ-");

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var balance = db.StockBalances.Single(item => item.StockCardId == card.Id && item.WarehouseId == warehouseId);
            balance.Quantity.ShouldBe(0m);
            balance.RowVersion.ShouldBeGreaterThan(rowVersion);
            var order = db.MarketplaceOrders.Single();
            order.Channel.ShouldBe(SalesChannel.B2C);
            db.StockDocuments.Single(item => item.Id == order.StockDocumentId).DocumentNo.ShouldStartWith("PZ-");
        }

        var rejected = await anon.PostAsJsonAsync("/api/storefront/checkout", new CheckoutStorefrontCommand
        {
            CustomerName = "Ayşe Yılmaz",
            City = "Kocaeli",
            Lines = [new StorefrontCheckoutLine { Slug = "demo-vitrin", Quantity = 1m }]
        });
        rejected.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.StockBalances.Single(item => item.StockCardId == card.Id && item.WarehouseId == warehouseId).Quantity.ShouldBe(0m);
            db.MarketplaceOrders.Count().ShouldBe(1);
        }
    }

    [Test]
    public async Task ShippingIsAddedOnlyBelowTheFreeThreshold()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var card = lookups.StockCards[0];
        await Receive(client, warehouseId, card.Id, 6m, 10m);
        await Publish(client, card.Id, "kargo-vitrin");
        (await client.PutAsJsonAsync($"/api/products/{card.Id}/channel-prices", new SaveChannelPricesCommand
        {
            Channels =
            [
                new ChannelPriceInput { Channel = SalesChannel.Store, SalePrice = 80m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Trendyol, SalePrice = 90m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Hepsiburada, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Ciceksepeti, VatRate = 20m }
            ]
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.PutAsJsonAsync($"/api/StockCards/{card.Id}/storefront-price", new SaveStorefrontPriceCommand { SalePrice = 60m }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await ShowUncategorized(client, shippingFee: 25m, threshold: 200m, bank: "TR00 0000 0000 0000 0000 0000 00 / Demo Hesap",
            collectionBank: await CollectionBankAsync(client));

        using var anon = _factory.CreateClient();
        var catalog = (await anon.GetFromJsonAsync<List<StorefrontProductDto>>("/api/storefront/products"))!;
        var listed = catalog.Single(item => item.Slug == "kargo-vitrin");
        listed.SalePrice.ShouldBe(60m);
        listed.CompareAtPrice.ShouldBe(80m);

        var small = await anon.PostAsJsonAsync("/api/storefront/checkout", Checkout("kargo-vitrin", "5551112233", "Havale-EFT", 1m));
        small.StatusCode.ShouldBe(HttpStatusCode.Created, await small.Content.ReadAsStringAsync());
        var smallOrder = await small.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>();
        smallOrder!.ShippingFee.ShouldBe(25m);
        smallOrder.Total.ShouldBe(85m);
        smallOrder.BankAccountInfo!.ShouldContain("TR00");

        var large = await anon.PostAsJsonAsync("/api/storefront/checkout", Checkout("kargo-vitrin", "5551112233", "Kapıda Ödeme", 4m));
        large.StatusCode.ShouldBe(HttpStatusCode.Created, await large.Content.ReadAsStringAsync());
        var largeOrder = await large.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>();
        largeOrder!.ShippingFee.ShouldBe(0m);
        largeOrder.Total.ShouldBe(240m);
        largeOrder.BankAccountInfo.ShouldBeNull();
    }

    [Test]
    public async Task CustomerCanTrackByPhoneAndCancelANewOrder()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var card = lookups.StockCards[0];
        await Receive(client, warehouseId, card.Id, 3m, 10m);
        await Publish(client, card.Id, "takip-vitrin");
        (await client.PutAsJsonAsync($"/api/products/{card.Id}/channel-prices", new SaveChannelPricesCommand
        {
            Channels =
            [
                new ChannelPriceInput { Channel = SalesChannel.Store, SalePrice = 80m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Trendyol, SalePrice = 90m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Hepsiburada, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Ciceksepeti, VatRate = 20m }
            ]
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var anon = _factory.CreateClient();
        var sale = await anon.PostAsJsonAsync("/api/storefront/checkout", Checkout("takip-vitrin", "0555 111 22 33", "Kapıda Ödeme", 2m));
        sale.StatusCode.ShouldBe(HttpStatusCode.Created, await sale.Content.ReadAsStringAsync());
        var created = await sale.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>();

        var missed = await anon.PostAsJsonAsync("/api/storefront/track-order", new TrackStorefrontOrderQuery
        {
            OrderNumber = created!.OrderNumber,
            Phone = "5550000000"
        });
        missed.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var tracked = await anon.PostAsJsonAsync("/api/storefront/track-order", new TrackStorefrontOrderQuery
        {
            OrderNumber = created.OrderNumber,
            Phone = "5551112233"
        });
        tracked.StatusCode.ShouldBe(HttpStatusCode.OK, await tracked.Content.ReadAsStringAsync());
        var open = await tracked.Content.ReadFromJsonAsync<StorefrontOrderTrackingDto>();
        open!.Status.ShouldBe("Yeni");
        open.CanCancel.ShouldBeTrue();
        open.Lines.Count.ShouldBe(1);
        open.Lines[0].Quantity.ShouldBe(2m);

        var cancelled = await anon.PostAsJsonAsync("/api/storefront/cancel-order", new CancelStorefrontOrderCommand
        {
            OrderNumber = created.OrderNumber,
            Phone = "5551112233"
        });
        cancelled.StatusCode.ShouldBe(HttpStatusCode.OK, await cancelled.Content.ReadAsStringAsync());
        var closed = await cancelled.Content.ReadFromJsonAsync<StorefrontOrderTrackingDto>();
        closed!.Status.ShouldBe("İptal");
        closed.CanCancel.ShouldBeFalse();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.StockBalances.Single(item => item.StockCardId == card.Id && item.WarehouseId == warehouseId).Quantity.ShouldBe(3m);
            db.StockDocuments.Count(item => item.DocumentType == StockDocumentType.ReturnIn && item.Status == DocumentStatus.Posted).ShouldBe(1);
        }

        var again = await anon.PostAsJsonAsync("/api/storefront/checkout", Checkout("takip-vitrin", "5551112233", "Kapıda Ödeme", 1m));
        again.StatusCode.ShouldBe(HttpStatusCode.Created, await again.Content.ReadAsStringAsync());
        var packedOrder = await again.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>();
        (await client.PatchAsJsonAsync($"/api/MarketplaceOrders/{packedOrder!.Id}/status", new SetMarketplaceOrderStatusCommand
        {
            Status = MarketplaceOrderStatus.Packed
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var rejected = await anon.PostAsJsonAsync("/api/storefront/cancel-order", new CancelStorefrontOrderCommand
        {
            OrderNumber = packedOrder.OrderNumber,
            Phone = "5551112233"
        });
        rejected.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.StockBalances.Single(item => item.StockCardId == card.Id && item.WarehouseId == warehouseId).Quantity.ShouldBe(2m);
        }
    }

    [Test]
    public async Task GiftCheckoutShowsOnPackingLabelsAndB2COrders()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var card = lookups!.StockCards.Single(item => item.Code == "000-0001");
        await Receive(client, lookups.Warehouses[0].Id, card.Id, 2m, 10m);
        await Publish(client, card.Id, "hediye-vitrin");
        await ShowUncategorized(client);

        using var anon = _factory.CreateClient();
        var sale = await anon.PostAsJsonAsync("/api/storefront/checkout", new CheckoutStorefrontCommand
        {
            CustomerName = "Ayşe Yılmaz",
            Phone = "5551112233",
            City = "Kocaeli",
            Address = "Demo sokak 1",
            PaymentMethod = "Kapıda Ödeme",
            WantGiftPackage = true,
            GiftNote = "İyi ki doğdun",
            Lines = [new StorefrontCheckoutLine { Slug = "hediye-vitrin", Quantity = 1m }]
        });
        sale.StatusCode.ShouldBe(HttpStatusCode.Created, await sale.Content.ReadAsStringAsync());

        var packing = (await client.GetFromJsonAsync<List<PackingLabelDto>>("/api/packing-labels"))!;
        packing.ShouldContain(item => item.WantGiftPackage && item.GiftNote == "İyi ki doğdun");

        var orders = (await client.GetFromJsonAsync<List<B2COrderDto>>("/api/B2CAdmin/orders"))!;
        orders.ShouldContain(item => item.WantGiftPackage && item.GiftNote == "İyi ki doğdun");
    }

    [Test]
    public async Task HiddenUncategorizedAndBufferedProductsStayOffTheStorefront()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var demo = lookups!.StockCards.Single(item => item.Code == "000-0001");
        var cup = lookups.StockCards.Single(item => item.Code == "KUP-0001");
        await Receive(client, lookups.Warehouses[0].Id, demo.Id, 2m, 10m);
        await Publish(client, demo.Id, "demo-gizli");
        await Publish(client, cup.Id, "kupa-vitrin");

        using var anon = _factory.CreateClient();
        var hidden = (await anon.GetFromJsonAsync<List<StorefrontProductDto>>("/api/storefront/products"))!;
        hidden.ShouldNotContain(item => item.Code == "000-0001");
        hidden.ShouldContain(item => item.Code == "KUP-0001" && item.Quantity == 24m);
        var categories = (await anon.GetFromJsonAsync<List<StorefrontCategoryDto>>("/api/storefront/categories"))!;
        categories.ShouldNotContain(item => item.Code == "000" || item.Name == "Kategorisiz Kartlar");
        categories.ShouldContain(item => item.Name == "Kupalar");

        await ShowUncategorized(client, hideUncategorized: true, hideOutOfStock: true, buffer: 24);
        var buffered = (await anon.GetFromJsonAsync<List<StorefrontProductDto>>("/api/storefront/products"))!;
        buffered.ShouldNotContain(item => item.Code == "KUP-0001");

        await ShowUncategorized(client, hideUncategorized: true, hideOutOfStock: true, buffer: 23);
        var oneLeft = (await anon.GetFromJsonAsync<List<StorefrontProductDto>>("/api/storefront/products"))!;
        oneLeft.Single(item => item.Code == "KUP-0001").Quantity.ShouldBe(1m);

        await ShowUncategorized(client, hideUncategorized: true, hideOutOfStock: false, buffer: 24);
        var shownEmpty = (await anon.GetFromJsonAsync<List<StorefrontProductDto>>("/api/storefront/products"))!;
        shownEmpty.Single(item => item.Code == "KUP-0001").Quantity.ShouldBe(0m);

        await ShowUncategorized(client, hideUncategorized: false, hideOutOfStock: true, buffer: 0);
        var both = (await anon.GetFromJsonAsync<List<StorefrontProductDto>>("/api/storefront/products"))!;
        both.ShouldContain(item => item.Code == "000-0001" && item.Quantity == 2m);
        both.ShouldContain(item => item.Code == "KUP-0001" && item.Quantity == 24m);
    }

    private static async Task ShowUncategorized(
        HttpClient client,
        bool hideUncategorized = false,
        bool hideOutOfStock = true,
        int buffer = 0,
        decimal shippingFee = 0m,
        decimal threshold = 0m,
        string? bank = null,
        int? collectionBank = null,
        bool storePickup = false)
    {
        var saved = await client.PutAsJsonAsync("/api/B2CAdmin/settings", new UpdateB2CSettingsCommand
        {
            HideUncategorizedProducts = hideUncategorized,
            HideOutOfStockProducts = hideOutOfStock,
            SafetyStockBuffer = buffer,
            B2CShippingFee = shippingFee,
            B2CFreeShippingThreshold = threshold,
            B2CBankAccountInfo = bank,
            B2CCollectionBankAccountId = collectionBank,
            B2CStorePickupEnabled = storePickup
        });
        saved.StatusCode.ShouldBe(HttpStatusCode.OK, await saved.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task CouponThatMeetsTheMinimumReducesTheCheckoutTotal()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var card = lookups!.StockCards.Single(item => item.Code == "000-0001");
        await Receive(client, lookups.Warehouses[0].Id, card.Id, 4m, 10m);
        await Publish(client, card.Id, "kupon-vitrin");

        await CreateCoupon(client, new CreateB2CCouponCommand
        {
            Code = "YUKSEK",
            DiscountType = CouponDiscountType.FixedAmount,
            DiscountValue = 10m,
            MinCartTotal = 500m
        });
        using var anon = _factory.CreateClient();
        var tooSmall = await anon.PostAsJsonAsync("/api/storefront/checkout", Checkout("kupon-vitrin", "5551112233", "Kapıda Ödeme", 1m, "YUKSEK"));
        tooSmall.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await tooSmall.Content.ReadAsStringAsync()).ShouldContain("yetersiz");

        await CreateCoupon(client, new CreateB2CCouponCommand
        {
            Code = "INDIRIM15",
            DiscountType = CouponDiscountType.FixedAmount,
            DiscountValue = 15m,
            MinCartTotal = 50m,
            UsageLimit = 5
        });
        var sale = await anon.PostAsJsonAsync("/api/storefront/checkout", Checkout("kupon-vitrin", "5551112233", "Kapıda Ödeme", 1m, "INDIRIM15"));
        sale.StatusCode.ShouldBe(HttpStatusCode.Created, await sale.Content.ReadAsStringAsync());
        var created = await sale.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>();
        created!.DiscountAmount.ShouldBe(15m);
        created.Total.ShouldBe(65m);

        var coupons = await client.GetFromJsonAsync<List<B2CCouponDto>>("/api/B2CAdmin/coupons");
        coupons!.Single(item => item.Code == "INDIRIM15").UsedCount.ShouldBe(1);
    }

    [Test]
    public async Task ExpiredOrExhaustedCouponIsRejected()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var card = lookups!.StockCards.Single(item => item.Code == "000-0001");
        await Receive(client, lookups.Warehouses[0].Id, card.Id, 4m, 10m);
        await Publish(client, card.Id, "kupon-vitrin");
        await CreateCoupon(client, new CreateB2CCouponCommand
        {
            Code = "ESKI",
            DiscountType = CouponDiscountType.FixedAmount,
            DiscountValue = 10m,
            ExpiresAt = DateTime.UtcNow.AddHours(-1)
        });

        using var anon = _factory.CreateClient();
        var expired = await anon.PostAsJsonAsync("/api/storefront/checkout", Checkout("kupon-vitrin", "5551112233", "Kapıda Ödeme", 1m, "ESKI"));
        expired.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await expired.Content.ReadAsStringAsync()).ShouldContain("süresi dolmuş");

        await CreateCoupon(client, new CreateB2CCouponCommand
        {
            Code = "TEK",
            DiscountType = CouponDiscountType.Percentage,
            DiscountValue = 10m,
            UsageLimit = 1
        });
        var first = await anon.PostAsJsonAsync("/api/storefront/checkout", Checkout("kupon-vitrin", "5551112233", "Kapıda Ödeme", 1m, "TEK"));
        first.StatusCode.ShouldBe(HttpStatusCode.Created, await first.Content.ReadAsStringAsync());
        (await first.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>())!.Total.ShouldBe(72m);

        var second = await anon.PostAsJsonAsync("/api/storefront/checkout", Checkout("kupon-vitrin", "5551112233", "Kapıda Ödeme", 1m, "TEK"));
        second.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await second.Content.ReadAsStringAsync()).ShouldContain("limit");

        var coupons = await client.GetFromJsonAsync<List<B2CCouponDto>>("/api/B2CAdmin/coupons");
        coupons!.Single(item => item.Code == "TEK").UsedCount.ShouldBe(1);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.MarketplaceOrders.Count().ShouldBe(1);
    }

    [Test]
    public async Task CardCheckoutReturnsDemoRedirectAndCompleteMarksPaid()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var card = lookups.StockCards[0];
        await Receive(client, warehouseId, card.Id, 2m, 10m);
        await Publish(client, card.Id, "kart-vitrin");
        (await client.PutAsJsonAsync($"/api/products/{card.Id}/channel-prices", new SaveChannelPricesCommand
        {
            Channels =
            [
                new ChannelPriceInput { Channel = SalesChannel.Store, SalePrice = 80m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Trendyol, SalePrice = 90m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Hepsiburada, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Ciceksepeti, VatRate = 20m }
            ]
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await ShowUncategorized(client, collectionBank: await CollectionBankAsync(client));

        using var anon = _factory.CreateClient();
        var sale = await anon.PostAsJsonAsync("/api/storefront/checkout", Checkout("kart-vitrin", "5552223344", "Kredi Kartı", 1m));
        sale.StatusCode.ShouldBe(HttpStatusCode.Created, await sale.Content.ReadAsStringAsync());
        var created = await sale.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>();
        created!.PaymentRedirectUrl.ShouldNotBeNullOrWhiteSpace();
        created.PaymentStatus.ShouldBe(PaymentStatus.Pending);
        created.PaymentRedirectUrl!.ShouldContain("/odeme/kart-sonuc");
        created.PaymentRedirectUrl.ShouldContain("token=");

        string token;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var order = db.MarketplaceOrders.Single(item => item.Id == created.Id);
            order.PaymentStatus.ShouldBe(PaymentStatus.Pending);
            order.PaymentToken.ShouldNotBeNullOrWhiteSpace();
            token = order.PaymentToken!;
        }

        var complete = await anon.PostAsJsonAsync("/api/storefront/payments/complete", new CompleteCardPaymentCommand
        {
            Token = token,
            OrderId = created.Id,
            Status = "success"
        });
        complete.StatusCode.ShouldBe(HttpStatusCode.OK, await complete.Content.ReadAsStringAsync());
        var paid = await complete.Content.ReadFromJsonAsync<CompleteCardPaymentResult>();
        paid!.PaymentStatus.ShouldBe(PaymentStatus.Paid);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var order = db.MarketplaceOrders.Single(item => item.Id == created.Id);
            order.PaymentStatus.ShouldBe(PaymentStatus.Paid);
            order.SaleRecordedAt.ShouldNotBeNull();
            var collection = db.FinanceDocuments.Include(item => item.Lines)
                .Single(item => item.SourceStockDocumentId == order.StockDocumentId);
            collection.DocumentType.ShouldBe(FinanceDocumentType.IncomingTransfer);
            collection.Status.ShouldBe(DocumentStatus.Posted);
            collection.TotalDebit.ShouldBe(80m);
            RetailEntries(db).Count(item => item.EntryType == CustomerLedgerEntryType.CreditSale).ShouldBe(1);
            RetailEntries(db).Single(item => item.FinanceDocumentId == collection.Id).PaymentMethod.ShouldBe(PaymentMethod.Card);
        }
    }

    [Test]
    public async Task TransferAndCardCheckoutNeedACollectionBank()
    {
        using var client = await LoginAsync();
        await PricedProductAsync(client, "banka-vitrin", 3m);
        await ShowUncategorized(client);

        using var anon = _factory.CreateClient();
        foreach (var method in new[] { "Havale-EFT", "Kredi Kartı" })
        {
            var rejected = await anon.PostAsJsonAsync("/api/storefront/checkout", Checkout("banka-vitrin", "5553334455", method, 1m));
            rejected.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await rejected.Content.ReadAsStringAsync()).ShouldContain("tahsilat banka hesabı");
        }

        var cashOnDelivery = await anon.PostAsJsonAsync("/api/storefront/checkout", Checkout("banka-vitrin", "5553334455", "Kapıda Ödeme", 1m));
        cashOnDelivery.StatusCode.ShouldBe(HttpStatusCode.Created, await cashOnDelivery.Content.ReadAsStringAsync());
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.MarketplaceOrders.Count().ShouldBe(1);
    }

    [Test]
    public async Task ConfirmedTransferRecordsSaleAndCollectionOnceAndUnlocksPacking()
    {
        using var client = await LoginAsync();
        await PricedProductAsync(client, "havale-vitrin", 3m);
        var bankId = await CollectionBankAsync(client);
        await ShowUncategorized(client, collectionBank: bankId);

        using var anon = _factory.CreateClient();
        var sale = await anon.PostAsJsonAsync("/api/storefront/checkout", Checkout("havale-vitrin", "5554445566", "Havale-EFT", 2m));
        sale.StatusCode.ShouldBe(HttpStatusCode.Created, await sale.Content.ReadAsStringAsync());
        var order = (await sale.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>())!;
        order.Total.ShouldBe(160m);

        var packEarly = await client.PatchAsJsonAsync($"/api/MarketplaceOrders/{order.Id}/status", new SetMarketplaceOrderStatusCommand { Status = MarketplaceOrderStatus.Packed });
        packEarly.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await packEarly.Content.ReadAsStringAsync()).ShouldContain("Ödemesi alınmamış");
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            RetailEntries(db).ShouldBeEmpty();
        }

        using (var clerk = await _factory.LoginAsAsync("StockClerk"))
        {
            (await clerk.PostAsync($"/api/B2CAdmin/orders/{order.Id}/transfer", content: null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        (await client.PostAsync($"/api/B2CAdmin/orders/{order.Id}/transfer", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.PostAsync($"/api/B2CAdmin/orders/{order.Id}/transfer", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var entries = RetailEntries(db);
            entries.Single(item => item.EntryType == CustomerLedgerEntryType.CreditSale).Amount.ShouldBe(160m);
            entries.Count.ShouldBe(2);
            var collection = db.FinanceDocuments.Include(item => item.Lines).Single();
            collection.DocumentType.ShouldBe(FinanceDocumentType.IncomingTransfer);
            collection.TotalDebit.ShouldBe(160m);
            collection.Lines.Single(line => line.Debit > 0).BankAccountId.ShouldBe(bankId);
        }

        (await client.PatchAsJsonAsync($"/api/MarketplaceOrders/{order.Id}/status", new SetMarketplaceOrderStatusCommand { Status = MarketplaceOrderStatus.Packed }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task ExpiredCardPaymentCancelsTheOrderAndReturnsStockAndCoupon()
    {
        using var client = await LoginAsync();
        var (cardId, warehouseId) = await PricedProductAsync(client, "sure-vitrin", 2m);
        await ShowUncategorized(client, collectionBank: await CollectionBankAsync(client));
        await CreateCoupon(client, new CreateB2CCouponCommand { Code = "SURE10", DiscountType = CouponDiscountType.FixedAmount, DiscountValue = 10m, IsActive = true });

        using var anon = _factory.CreateClient();
        var sale = await anon.PostAsJsonAsync("/api/storefront/checkout", Checkout("sure-vitrin", "5556667788", "Kredi Kartı", 2m, "SURE10"));
        sale.StatusCode.ShouldBe(HttpStatusCode.Created, await sale.Content.ReadAsStringAsync());
        var order = (await sale.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>())!;

        using (var scope = _factory.Services.CreateScope())
        {
            var expiry = scope.ServiceProvider.GetRequiredService<CardPaymentExpiry>();
            (await expiry.ExpireAsync(DateTimeOffset.UtcNow - CardPaymentExpiry.Timeout, CancellationToken.None)).ShouldBe(0);
            (await expiry.ExpireAsync(DateTimeOffset.UtcNow.AddMinutes(1), CancellationToken.None)).ShouldBe(1);
        }

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var expired = db.MarketplaceOrders.AsNoTracking().Single(item => item.Id == order.Id);
            expired.PaymentStatus.ShouldBe(PaymentStatus.Failed);
            expired.Status.ShouldBe(MarketplaceOrderStatus.Cancelled);
            db.StockBalances.AsNoTracking().Single(item => item.StockCardId == cardId && item.WarehouseId == warehouseId).Quantity.ShouldBe(2m);
            db.B2CCoupons.AsNoTracking().Single(item => item.Code == "SURE10").UsedCount.ShouldBe(0);
            RetailEntries(db).ShouldBeEmpty();
            db.FinanceDocuments.ShouldBeEmpty();
        }

        var again = await anon.PostAsJsonAsync("/api/storefront/checkout", Checkout("sure-vitrin", "5556667788", "Kapıda Ödeme", 2m));
        again.StatusCode.ShouldBe(HttpStatusCode.Created, await again.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task CollectionBankMustBeAnActiveAccountOfTheCompany()
    {
        using var client = await LoginAsync();
        var bankId = await CollectionBankAsync(client);
        var saved = await client.PutAsJsonAsync("/api/B2CAdmin/settings", new UpdateB2CSettingsCommand { B2CCollectionBankAccountId = bankId });
        saved.StatusCode.ShouldBe(HttpStatusCode.OK, await saved.Content.ReadAsStringAsync());
        var settings = (await saved.Content.ReadFromJsonAsync<B2CSettingsDto>())!;
        settings.B2CCollectionBankAccountId.ShouldBe(bankId);
        settings.BankAccountOptions.ShouldContain(option => option.Id == bankId);

        (await client.PutAsJsonAsync("/api/B2CAdmin/settings", new UpdateB2CSettingsCommand { B2CCollectionBankAccountId = bankId + 999 }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private static List<Tasko.Domain.Entities.CustomerLedgerEntry> RetailEntries(ApplicationDbContext db) => db.CustomerLedgerEntries.AsNoTracking()
        .Where(item => db.Customers.Any(customer => customer.Id == item.CustomerId && customer.IsRetailDefault))
        .ToList();

    /// <summary>Stoklu, mağaza fiyatı 80 TL olan ve vitrinde yayında bir kart açar.</summary>
    private async Task<(int CardId, int WarehouseId)> PricedProductAsync(HttpClient client, string slug, decimal quantity)
    {
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var card = lookups!.StockCards[0];
        var warehouseId = lookups.Warehouses[0].Id;
        await Receive(client, warehouseId, card.Id, quantity, 10m);
        await Publish(client, card.Id, slug);
        (await client.PutAsJsonAsync($"/api/products/{card.Id}/channel-prices", new SaveChannelPricesCommand
        {
            Channels =
            [
                new ChannelPriceInput { Channel = SalesChannel.Store, SalePrice = 80m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Trendyol, SalePrice = 90m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Hepsiburada, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Ciceksepeti, VatRate = 20m }
            ]
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return (card.Id, warehouseId);
    }

    private static async Task<int> CollectionBankAsync(HttpClient client)
    {
        var bank = await client.PostAsJsonAsync("/api/Banks", new SaveBankCommand { Name = "Vitrin Bankası", SwiftCode = "TGBATRIS" });
        bank.StatusCode.ShouldBe(HttpStatusCode.Created, await bank.Content.ReadAsStringAsync());
        var bankId = (await bank.Content.ReadFromJsonAsync<BankDto>())!.Id;
        var account = await client.PostAsJsonAsync("/api/BankAccounts", new SaveBankAccountCommand
        {
            Name = "Vitrin Tahsilat",
            BankId = bankId,
            Iban = "TR330006100519786457841326",
            AccountType = BankAccountType.Checking
        });
        account.StatusCode.ShouldBe(HttpStatusCode.Created, await account.Content.ReadAsStringAsync());
        return (await account.Content.ReadFromJsonAsync<BankAccountDto>())!.Id;
    }

    [Test]
    public async Task CardPaymentNeedsItsTokenAndExplicitSuccess()
    {
        using var anon = _factory.CreateClient();
        var (orderId, token) = await PendingCardOrderAsync(anon);

        var byIdOnly = await anon.PostAsJsonAsync("/api/storefront/payments/complete", new CompleteCardPaymentCommand { OrderId = orderId, Status = "success" });
        byIdOnly.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var wrongToken = await anon.PostAsJsonAsync("/api/storefront/payments/complete", new CompleteCardPaymentCommand { Token = "baska-jeton", OrderId = orderId, Status = "success" });
        wrongToken.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var otherOrder = await anon.PostAsJsonAsync("/api/storefront/payments/complete", new CompleteCardPaymentCommand { Token = token, OrderId = orderId + 1, Status = "success" });
        otherOrder.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        PaymentStatusOf(orderId).ShouldBe(PaymentStatus.Pending);

        var noStatus = await anon.PostAsJsonAsync("/api/storefront/payments/complete", new CompleteCardPaymentCommand { Token = token });
        noStatus.StatusCode.ShouldBe(HttpStatusCode.OK, await noStatus.Content.ReadAsStringAsync());
        PaymentStatusOf(orderId).ShouldBe(PaymentStatus.Failed);
    }

    [Test]
    public async Task WithMerchantKeysTheBrowserCannotMarkAnOrderPaid()
    {
        var paytr = new FakePayTr();
        await using var live = LiveFactory(paytr);
        using var anon = live.CreateClient();
        var (orderId, token) = await PendingCardOrderAsync(anon, live: true);

        var complete = await anon.PostAsJsonAsync("/api/storefront/payments/complete", new CompleteCardPaymentCommand { Token = token, OrderId = orderId, Status = "success" });
        complete.StatusCode.ShouldBe(HttpStatusCode.OK, await complete.Content.ReadAsStringAsync());
        var result = (await complete.Content.ReadFromJsonAsync<CompleteCardPaymentResult>())!;
        result.PaymentStatus.ShouldBe(PaymentStatus.Pending);
        result.Message.ShouldBe("Ödeme onayı bekleniyor.");
        PaymentStatusOf(orderId).ShouldBe(PaymentStatus.Pending);
    }

    /// <summary>Stoklu, vitrinde yayında bir kart açar ve anonim kart ödemeli sipariş verir.</summary>
    private async Task<(int OrderId, string Token)> PendingCardOrderAsync(HttpClient anon, bool live = false)
    {
        using var client = await LoginAsync();

        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var card = lookups!.StockCards[0];
        await Receive(client, lookups.Warehouses[0].Id, card.Id, 2m, 10m);
        await Publish(client, card.Id, "kart-vitrin");
        (await client.PutAsJsonAsync($"/api/products/{card.Id}/channel-prices", new SaveChannelPricesCommand
        {
            Channels =
            [
                new ChannelPriceInput { Channel = SalesChannel.Store, SalePrice = 80m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Trendyol, SalePrice = 90m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Hepsiburada, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Ciceksepeti, VatRate = 20m }
            ]
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await ShowUncategorized(client, collectionBank: await CollectionBankAsync(client));
        if (live)
        {
            // Ayar kaydı iletişim e-postasını sıfırlar; PayTR e-posta istediği için sonra yazılır.
            await SetContactEmailAsync();
        }

        var sale = await anon.PostAsJsonAsync("/api/storefront/checkout", Checkout("kart-vitrin", "5552223344", "Kredi Kartı", 1m));
        sale.StatusCode.ShouldBe(HttpStatusCode.Created, await sale.Content.ReadAsStringAsync());
        var created = (await sale.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>())!;
        created.PaymentStatus.ShouldBe(PaymentStatus.Pending);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return (created.Id, db.MarketplaceOrders.Single(item => item.Id == created.Id).PaymentToken!);
    }

    private PaymentStatus PaymentStatusOf(int orderId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return db.MarketplaceOrders.AsNoTracking().Single(item => item.Id == orderId).PaymentStatus;
    }

    private static async Task CreateCoupon(HttpClient client, CreateB2CCouponCommand command)
    {
        var response = await client.PostAsJsonAsync("/api/B2CAdmin/coupons", command);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
    }

    private static CheckoutStorefrontCommand Checkout(string slug, string phone, string payment, decimal quantity, string? coupon = null) => new()
    {
        CustomerName = "Ayşe Yılmaz",
        Phone = phone,
        City = "Kocaeli",
        Address = "Demo sokak 1",
        PaymentMethod = payment,
        CouponCode = coupon,
        Lines = [new StorefrontCheckoutLine { Slug = slug, Quantity = quantity }]
    };

    private async Task Publish(HttpClient client, int stockCardId, string slug)
    {
        var detail = await client.GetFromJsonAsync<StockCardDetailDto>($"/api/StockCards/{stockCardId}");
        var published = await client.PutAsJsonAsync($"/api/StockCards/{stockCardId}", new UpdateStockCardCommand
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
            PurchasePrice = detail.PurchasePrice,
            StorePrice = detail.StorePrice,
            WebPrice = detail.WebPrice,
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

    private async Task<HttpClient> LoginAsync()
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
