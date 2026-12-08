using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Sales.ChannelPrices.Commands.SaveChannelPrices;
using Tasko.Application.Sales.ChannelPrices.Queries.GetChannelPrices;
using Tasko.Domain.Sales;
using Tasko.Application.Inventory.StockCards.Commands.CreateStockCard;
using Tasko.Application.Inventory.StockCards.Queries.GetBundleComponents;
using Tasko.Application.Inventory.StockCards.Queries.GetStockCardForm;
using Tasko.Application.Inventory.StockCards.Queries.GetStockCards;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;
using Tasko.Application.Sales.Marketplace.Commands.UpsertMarketplaceMapping;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

public class BundleAndVariantApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task VariantKeepsItsOwnBarcodeAndBundleSalePostsComponentCosts()
    {
        using var client = await LoginAsync();
        var form = await client.GetFromJsonAsync<StockCardFormDto>("/api/StockCards/form");
        var category = form!.Categories.Single(item => item.Code == "000");

        var emptySet = await client.PostAsJsonAsync("/api/StockCards", Card(category, "Boş set", isBundle: true));
        emptySet.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var parentId = await CreateCardAsync(client, Card(category, "Ayıcık"));
        var variantWithoutTrait = await client.PostAsJsonAsync("/api/StockCards", Card(category, "Ayıcık varyant", parentId));
        variantWithoutTrait.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var variantId = await CreateCardAsync(client, Card(category, "Ayıcık Kırmızı M", parentId, "8690000000201", "Kırmızı", "M"));
        var mugId = await CreateCardAsync(client, Card(category, "Kupa", barcode: "8690000000101"));
        var bearId = await CreateCardAsync(client, Card(category, "Peluş Ayı", barcode: "8690000000102"));
        var boxId = await CreateCardAsync(client, Card(category, "Hediye Kutusu", barcode: "8690000000103"));
        var setId = await CreateCardAsync(client, Card(
            category,
            "Sevgililer Günü Hediye Seti",
            barcode: "8690000000301",
            isBundle: true,
            components:
            [
                new BundleComponentInput { StockCardId = mugId, Quantity = 1m },
                new BundleComponentInput { StockCardId = bearId, Quantity = 1m },
                new BundleComponentInput { StockCardId = boxId, Quantity = 1m }
            ]));

        var cards = (await client.GetFromJsonAsync<List<StockCardListItemDto>>("/api/StockCards"))!;
        var variant = cards.Single(item => item.Id == variantId);
        variant.ParentProductId.ShouldBe(parentId);
        variant.ParentName.ShouldBe("Ayıcık");
        variant.Color.ShouldBe("Kırmızı");
        variant.Size.ShouldBe("M");
        variant.Barcode.ShouldBe("8690000000201");
        variant.IsBundle.ShouldBeFalse();
        cards.Single(item => item.Id == setId).IsBundle.ShouldBeTrue();

        var recipe = await client.GetFromJsonAsync<List<BundleComponentDto>>($"/api/StockCards/{setId}/components");
        recipe!.Select(item => item.StockCardId).ShouldBe([mugId, bearId, boxId]);

        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var receipt = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = new DateOnly(2026, 11, 15),
            WarehouseId = warehouseId,
            Lines =
            [
                Line(mugId, 4m, 10m),
                Line(bearId, 4m, 20m),
                Line(boxId, 4m, 5m)
            ]
        });
        receipt.StatusCode.ShouldBe(HttpStatusCode.Created);
        var receiptId = await receipt.Content.ReadFromJsonAsync<int>();
        (await client.PostAsync($"/api/StockEntries/{receiptId}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var price = await client.PutAsJsonAsync("/api/ChannelPrices", new SaveChannelPricesCommand
        {
            StockCardId = setId,
            Channels =
            [
                new ChannelPriceInput { Channel = SalesChannel.Store, SalePrice = 100m, VatRate = 20m, CommissionRate = 10m, OutgoingShippingCost = 10m },
                new ChannelPriceInput { Channel = SalesChannel.Trendyol, SalePrice = 100m, VatRate = 20m, CommissionRate = 10m, OutgoingShippingCost = 10m },
                new ChannelPriceInput { Channel = SalesChannel.Hepsiburada, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Ciceksepeti, VatRate = 20m }
            ]
        });
        price.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await client.PutAsJsonAsync("/api/MarketplaceMappings", new UpsertMarketplaceMappingCommand
        {
            StockCardId = setId,
            Channel = SalesChannel.Trendyol,
            ExternalSku = "TY-SET-1",
            ExternalBarcode = "8690000000301"
        })).StatusCode.ShouldBe(HttpStatusCode.OK);

        var sale = await client.PostAsJsonAsync("/api/MarketplaceOrders", new IngestMarketplaceOrderCommand
        {
            OrderNumber = "TY-BUNDLE-1",
            Channel = SalesChannel.Trendyol,
            CustomerName = "Set Müşterisi",
            Lines = [new MarketplaceOrderLineInput { ExternalBarcode = "8690000000301", Quantity = 1m }]
        });
        sale.StatusCode.ShouldBe(HttpStatusCode.Created, await sale.Content.ReadAsStringAsync());
        var result = await sale.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>();
        result!.Total.ShouldBe(100m);
        (await client.PatchAsJsonAsync($"/api/MarketplaceOrders/{result.Id}/status", new { status = MarketplaceOrderStatus.Shipped }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        Balance(mugId, warehouseId).Quantity.ShouldBe(3m);
        Balance(mugId, warehouseId).AverageUnitCost.ShouldBe(10m);
        Balance(bearId, warehouseId).Quantity.ShouldBe(3m);
        Balance(bearId, warehouseId).AverageUnitCost.ShouldBe(20m);
        Balance(boxId, warehouseId).Quantity.ShouldBe(3m);
        Balance(boxId, warehouseId).AverageUnitCost.ShouldBe(5m);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.StockBalances.Any(item => item.StockCardId == setId).ShouldBeFalse();
            var documentId = db.StockDocuments.Single(item => item.DocumentNo == result.DocumentNo).Id;
            var movements = db.StockLedgerEntries.Where(item => item.StockDocumentId == documentId).OrderBy(item => item.Id).ToList();
            movements.Count.ShouldBe(3);
            movements.Select(item => item.StockCardId).ShouldBe([mugId, bearId, boxId]);
            movements.Select(item => item.Quantity).ShouldBe([-1m, -1m, -1m]);
            movements.Select(item => item.UnitCost).ShouldBe([10m, 20m, 5m]);
            movements.Select(item => item.UnitPrice).ShouldBe([100m, 0m, 0m]);
            movements.Select(item => item.ChannelDeductionSnapshot).ShouldBe([22m, 0m, 0m]);
            movements.Select(item => item.NetProfitSnapshot).ShouldBe([34.1666m, 0m, 0m]);
            var syncs = db.MarketplaceStockSyncs.OrderBy(item => item.StockCardId).ToList();
            syncs.Select(item => item.StockCardId).ShouldBe([mugId, bearId, boxId]);
            syncs.ShouldAllBe(item => item.Quantity == 3m && item.Status == "Queued");
        }

        var oversell = await client.PostAsJsonAsync("/api/MarketplaceOrders", new IngestMarketplaceOrderCommand
        {
            OrderNumber = "TY-BUNDLE-OVER",
            Channel = SalesChannel.Trendyol,
            CustomerName = "Set Müşterisi",
            Lines = [new MarketplaceOrderLineInput { ExternalBarcode = "8690000000301", Quantity = 5m }]
        });
        oversell.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await oversell.Content.ReadAsStringAsync()).ShouldContain("Satılabilir stok yetersiz.");
        Balance(mugId, warehouseId).Quantity.ShouldBe(3m);
        Balance(bearId, warehouseId).Quantity.ShouldBe(3m);
        Balance(boxId, warehouseId).Quantity.ShouldBe(3m);
    }

    [Test]
    public async Task ValentineSetSealsTrendyolProfitOnlyOnTheFirstComponentLine()
    {
        using var client = await LoginAsync();
        var form = await client.GetFromJsonAsync<StockCardFormDto>("/api/StockCards/form");
        var category = form!.Categories.Single(item => item.Code == "000");
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;

        var mugId = await CreateCardAsync(client, Card(category, "Kupa", barcode: "8690000000411"));
        var bearId = await CreateCardAsync(client, Card(category, "Peluş Ayı", barcode: "8690000000412"));
        var boxId = await CreateCardAsync(client, Card(category, "Hediye Kutusu", barcode: "8690000000413"));
        var setId = await CreateCardAsync(client, Card(category, "Sevgililer Günü Hediye Seti", barcode: "8690000000410", isBundle: true, components:
        [
            new BundleComponentInput { StockCardId = mugId, Quantity = 1m },
            new BundleComponentInput { StockCardId = bearId, Quantity = 1m },
            new BundleComponentInput { StockCardId = boxId, Quantity = 1m }
        ]));

        var receipt = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = new DateOnly(2026, 11, 15),
            WarehouseId = warehouseId,
            Lines = [Line(mugId, 1m, 10m), Line(bearId, 1m, 20m), Line(boxId, 1m, 5m)]
        });
        receipt.StatusCode.ShouldBe(HttpStatusCode.Created);
        var receiptId = await receipt.Content.ReadFromJsonAsync<int>();
        (await client.PostAsync($"/api/StockEntries/{receiptId}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var channels = new List<ChannelPriceInput>
        {
            new() { Channel = SalesChannel.Store, SalePrice = 149.90m, VatRate = 20m, CommissionRate = 21m },
            new() { Channel = SalesChannel.Trendyol, SalePrice = 149.90m, VatRate = 20m, CommissionRate = 21m },
            new() { Channel = SalesChannel.Hepsiburada, VatRate = 20m },
            new() { Channel = SalesChannel.Ciceksepeti, VatRate = 20m }
        };
        (await client.PutAsJsonAsync("/api/ChannelPrices", new SaveChannelPricesCommand { StockCardId = setId, Channels = channels }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var listed = await client.GetFromJsonAsync<ChannelPriceListDto>($"/api/ChannelPrices?stockCardId={setId}");
        listed!.UnitCost.ShouldBe(35m);
        var trendyol = listed.Channels.Single(item => item.Channel == SalesChannel.Trendyol);
        var expected = NetProfitCalculator.Calculate(new NetProfitRequest(
            149.90m, 35m, 20m, 21m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m));
        trendyol.CommissionAmount.ShouldBe(expected.CommissionAmount);
        trendyol.NetVat.ShouldBe(expected.NetVat);
        trendyol.NetProfit.ShouldBe(64.2710m);
        trendyol.MarginPercent.ShouldBe(42.8759m);

        (await client.PutAsJsonAsync("/api/MarketplaceMappings", new UpsertMarketplaceMappingCommand
        {
            StockCardId = setId,
            Channel = SalesChannel.Trendyol,
            ExternalSku = "TY-VAL-1",
            ExternalBarcode = "8690000000410"
        })).StatusCode.ShouldBe(HttpStatusCode.OK);

        var sale = await client.PostAsJsonAsync("/api/MarketplaceOrders", new IngestMarketplaceOrderCommand
        {
            OrderNumber = "TY-VAL-ORDER-1",
            Channel = SalesChannel.Trendyol,
            CustomerName = "Sevgililer Günü Müşterisi",
            Lines = [new MarketplaceOrderLineInput { ExternalBarcode = "8690000000410", Quantity = 1m }]
        });
        sale.StatusCode.ShouldBe(HttpStatusCode.Created, await sale.Content.ReadAsStringAsync());
        var result = await sale.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>();
        (await client.PatchAsJsonAsync($"/api/MarketplaceOrders/{result!.Id}/status", new { status = MarketplaceOrderStatus.Shipped }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var documentId = db.StockDocuments.Single(item => item.DocumentNo == result!.DocumentNo).Id;
        var movements = db.StockLedgerEntries
            .Where(item => item.StockDocumentId == documentId)
            .OrderBy(item => item.Id)
            .ToList();
        movements.Select(item => item.ChannelDeductionSnapshot).ShouldBe([37.7748m, 0m, 0m]);
        movements.Select(item => item.NetProfitSnapshot).ShouldBe([64.2710m, 0m, 0m]);
    }

    private static CreateStockCardCommand Card(
        StockCategoryOptionDto category,
        string name,
        int? parentId = null,
        string? barcode = null,
        string? color = null,
        string? size = null,
        bool isBundle = false,
        List<BundleComponentInput>? components = null)
    {
        return new CreateStockCardCommand
        {
            CategoryId = category.Id,
            Name = name,
            Barcode = barcode,
            ParentProductId = parentId,
            Color = color,
            Size = size,
            IsBundle = isBundle,
            Components = components ?? [],
            CardType = category.CardType,
            UnitCode = category.UnitCode,
            CanPurchase = category.CanPurchase,
            CanSell = true,
            PurchaseVatRate = category.PurchaseVatRate,
            SalesVatRate = category.SalesVatRate
        };
    }

    private static async Task<int> CreateCardAsync(HttpClient client, CreateStockCardCommand command)
    {
        var response = await client.PostAsJsonAsync("/api/StockCards", command);
        if (!response.IsSuccessStatusCode)
        {
            throw new Exception(await response.Content.ReadAsStringAsync());
        }

        return await response.Content.ReadFromJsonAsync<int>();
    }

    private static Tasko.Application.Inventory.StockEntries.StockEntryLineInput Line(int stockCardId, decimal quantity, decimal unitCost)
    {
        return new Tasko.Application.Inventory.StockEntries.StockEntryLineInput
        {
            StockCardId = stockCardId,
            Quantity = quantity,
            UnitCost = unitCost
        };
    }

    private Tasko.Domain.Entities.StockBalance Balance(int stockCardId, int warehouseId)
    {
        using var scope = _factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().StockBalances
            .Single(item => item.StockCardId == stockCardId && item.WarehouseId == warehouseId);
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
        if (!response.IsSuccessStatusCode)
        {
            throw new Exception(await response.Content.ReadAsStringAsync());
        }

        return client;
    }
}
