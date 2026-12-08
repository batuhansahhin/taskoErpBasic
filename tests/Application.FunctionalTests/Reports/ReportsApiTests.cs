using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Inventory.StockCards.Queries.GetStockCardDetail;
using Tasko.Application.Inventory.StockAdjustments.Queries.GetStockLedger;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Reports.Queries.GetSalesProfit;
using Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;
using Tasko.Domain.Enums;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Tasko.ApiTests;

public class ReportsApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task B2CSaleAppearsAsOutgoingMovementAndProfitUsesItsCost()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var card = lookups.StockCards[0];
        var stockCardId = card.Id;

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
                    Quantity = 5m,
                    UnitCost = 10m
                }
            ]
        });
        received.StatusCode.ShouldBe(HttpStatusCode.Created);
        var receiptId = await received.Content.ReadFromJsonAsync<int>();
        (await client.PostAsync($"/api/StockEntries/{receiptId}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await client.PostAsJsonAsync("/api/B2CAdmin/products/bulk-update", new
        {
            stockCardIds = new[] { stockCardId },
            action = "Publish"
        })).StatusCode.ShouldBe(HttpStatusCode.OK);

        var sale = await client.PostAsJsonAsync("/api/MarketplaceOrders", new IngestMarketplaceOrderCommand
        {
            OrderNumber = "B2C-RPT-1",
            Channel = SalesChannel.B2C,
            CustomerName = "Rapor Müşterisi",
            Lines = [new MarketplaceOrderLineInput { ExternalBarcode = card.Barcode!, Quantity = 2m }]
        });
        sale.StatusCode.ShouldBe(HttpStatusCode.Created, await sale.Content.ReadAsStringAsync());
        var saleOrder = await sale.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>();
        (await client.PatchAsJsonAsync($"/api/MarketplaceOrders/{saleOrder!.Id}/status", new { status = MarketplaceOrderStatus.Shipped }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var ledger = await client.GetFromJsonAsync<StockLedgerPageDto>("/api/StockLedger?search=8690000000001");
        var b2cSale = ledger!.Items.Single(item => item.DocumentType == StockDocumentType.MarketplaceSale);
        b2cSale.DocumentNo.ShouldStartWith("PZ-");
        b2cSale.SignedQuantity.ShouldBe(-2m);
        b2cSale.UnitCost.ShouldBe(10m);
        b2cSale.UnitPrice.ShouldBe(80m);

        var detail = await client.GetFromJsonAsync<StockCardDetailDto>($"/api/StockCards/{stockCardId}");
        var cardMovement = detail!.Movements.Single(item => item.DocumentType == StockDocumentType.MarketplaceSale);
        cardMovement.DocumentNo.ShouldStartWith("PZ-");
        cardMovement.Quantity.ShouldBe(-2m);
        cardMovement.UnitCost.ShouldBe(10m);

        var profit = await client.GetFromJsonAsync<SalesProfitDto>("/api/Reports/sales-profit");
        var row = profit!.Items.Single(item => item.StockCardId == stockCardId);
        row.QuantitySold.ShouldBe(2m);
        row.NetSales.ShouldBe(160m);
        row.CostOfGoods.ShouldBe(20m);
        row.MarketplaceDeduction.ShouldBe(0m);
        row.NetProfit.ShouldBe(116.6668m);
        profit.CostOfGoods.ShouldBe(20m);
        profit.NetProfit.ShouldBe(116.6668m);

        var b2cOnly = await client.GetFromJsonAsync<SalesProfitDto>("/api/Reports/sales-profit?channel=B2C");
        b2cOnly!.Items.ShouldContain(item => item.StockCardId == stockCardId);
        var marketplaceOnly = await client.GetFromJsonAsync<SalesProfitDto>("/api/Reports/sales-profit?channel=Marketplace");
        marketplaceOnly!.Items.ShouldBeEmpty();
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
