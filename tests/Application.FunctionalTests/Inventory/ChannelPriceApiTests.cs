using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Sales.ChannelPrices.Commands.PreviewChannelPrices;
using Tasko.Application.Sales.ChannelPrices.Commands.SaveChannelPrices;
using Tasko.Application.Sales.ChannelPrices.Queries.GetChannelPrices;
using Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;
using Tasko.Application.Sales.Marketplace.Commands.UpsertMarketplaceMapping;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

public class ChannelPriceApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task StoreDeductionIsSealedAndTrendyolPreviewShowsTheLoss()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var stockCardId = lookups.StockCards[0].Id;

        var received = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = new DateOnly(2026, 11, 15),
            WarehouseId = warehouseId,
            Lines =
            [
                new Tasko.Application.Inventory.StockEntries.StockEntryLineInput
                {
                    StockCardId = stockCardId,
                    Quantity = 1m,
                    UnitCost = 100m
                }
            ]
        });
        received.StatusCode.ShouldBe(HttpStatusCode.Created);
        var receiptId = await received.Content.ReadFromJsonAsync<int>();
        (await client.PostAsync($"/api/StockEntries/{receiptId}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var channels = new List<ChannelPriceInput>
        {
            new() { Channel = SalesChannel.Store, SalePrice = 80m, VatRate = 20m, CommissionRate = 10m, OutgoingShippingCost = 15m, PackagingCost = 2m },
            new() { Channel = SalesChannel.Trendyol, SalePrice = 149.90m, VatRate = 20m, CommissionRate = 15m, OutgoingShippingCost = 35m, PackagingCost = 5m, EstimatedReturnRate = 10m },
            new() { Channel = SalesChannel.Hepsiburada, VatRate = 20m },
            new() { Channel = SalesChannel.Ciceksepeti, VatRate = 20m }
        };

        var saved = await client.PutAsJsonAsync("/api/ChannelPrices", new SaveChannelPricesCommand
        {
            StockCardId = stockCardId,
            Channels = channels
        });
        saved.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var listed = await client.GetFromJsonAsync<ChannelPriceListDto>($"/api/ChannelPrices?stockCardId={stockCardId}");
        listed!.UnitCost.ShouldBe(100m);
        var trendyol = listed.Channels.Single(item => item.Channel == SalesChannel.Trendyol);
        trendyol.CommissionAmount.ShouldBe(22.4850m);
        trendyol.ServiceVat.ShouldBe(4.4970m);
        trendyol.ChannelDeduction.ShouldBe(66.9820m);
        trendyol.ReturnRisk.ShouldBe(4m);
        trendyol.ReturnCostCredit.ShouldBe(10m);
        trendyol.NetVat.ShouldBe(3.8196m);
        trendyol.NetProfit.ShouldBe(-14.9016m);

        var preview = await client.PostAsJsonAsync("/api/ChannelPrices/preview", new PreviewChannelPricesCommand
        {
            UnitCost = 100m,
            Channels = channels
        });
        preview.StatusCode.ShouldBe(HttpStatusCode.OK);
        var previewRows = await preview.Content.ReadFromJsonAsync<List<ChannelPriceRowDto>>();
        previewRows!.Single(item => item.Channel == SalesChannel.Trendyol).NetProfit.ShouldBe(-14.9016m);

        (await client.PutAsJsonAsync("/api/MarketplaceMappings", new UpsertMarketplaceMappingCommand
        {
            StockCardId = stockCardId,
            Channel = SalesChannel.Trendyol,
            ExternalSku = "TY-PRICE-SKU",
            ExternalBarcode = "TY-PRICE-8690000000001"
        })).StatusCode.ShouldBe(HttpStatusCode.OK);

        var sale = await client.PostAsJsonAsync("/api/MarketplaceOrders", new IngestMarketplaceOrderCommand
        {
            OrderNumber = "TY-PRICE-1",
            Channel = SalesChannel.Trendyol,
            CustomerName = "Kanal Müşterisi",
            Lines = [new MarketplaceOrderLineInput { ExternalBarcode = "TY-PRICE-8690000000001", Quantity = 1m }]
        });
        sale.StatusCode.ShouldBe(HttpStatusCode.Created, await sale.Content.ReadAsStringAsync());
        var order = await sale.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>();
        (await client.PatchAsJsonAsync($"/api/MarketplaceOrders/{order!.Id}/status", new { status = MarketplaceOrderStatus.Shipped }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var movement = db.StockLedgerEntries.Single(entry => entry.StockCardId == stockCardId && entry.Quantity < 0);
        movement.UnitCost.ShouldBe(100m);
        movement.UnitPrice.ShouldBe(149.90m);
        movement.ChannelDeductionSnapshot.ShouldBe(70.9820m);
        movement.NetProfitSnapshot.ShouldBe(-14.9016m);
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
