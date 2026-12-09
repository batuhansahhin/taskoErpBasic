using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Dashboard.Queries.GetOwnerDashboard;
using Tasko.Application.Inventory.StockAdjustments;
using Tasko.Application.Inventory.StockAdjustments.Commands.RecordWaste;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Parties.Customers.Commands.CreateCustomer;
using Tasko.Application.Parties.Customers.Commands.RecordCustomerOpeningBalance;
using Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;
using Tasko.Domain.Enums;
using Tasko.Domain.Sales;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Tasko.ApiTests;

public class OwnerDashboardApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task DashboardSplitsTodayProfitCriticalStockDeadStockAndCredit()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var soldCard = lookups.StockCards[0];
        var idleCard = lookups.StockCards[1];

        await Receive(client, warehouseId, soldCard.Id, 5m, 10m);
        (await client.PostAsJsonAsync("/api/B2CAdmin/products/bulk-update", new
        {
            stockCardIds = new[] { soldCard.Id },
            action = "Publish"
        })).StatusCode.ShouldBe(HttpStatusCode.OK);
        var sale = await client.PostAsJsonAsync("/api/MarketplaceOrders", new IngestMarketplaceOrderCommand
        {
            OrderNumber = "B2C-DASH-1",
            Channel = SalesChannel.B2C,
            CustomerName = "Vitrin Müşterisi",
            Lines = [new MarketplaceOrderLineInput { ExternalBarcode = soldCard.Barcode!, Quantity = 2m }]
        });
        sale.StatusCode.ShouldBe(HttpStatusCode.Created, await sale.Content.ReadAsStringAsync());
        var saleOrder = await sale.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>();
        (await client.PatchAsJsonAsync($"/api/MarketplaceOrders/{saleOrder!.Id}/status", new { status = MarketplaceOrderStatus.Shipped }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var waste = await client.PostAsJsonAsync("/api/StockAdjustments/waste", new RecordWasteCommand
        {
            WarehouseId = warehouseId,
            StockCardId = soldCard.Id,
            Quantity = 1m
        });
        waste.StatusCode.ShouldBe(HttpStatusCode.OK);
        var wasted = await waste.Content.ReadFromJsonAsync<StockMovementResultDto>();
        (await client.PostAsync($"/api/StockEntries/{wasted!.DocumentId}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await Receive(client, warehouseId, idleCard.Id, 2m, 4m);

        var created = await client.PostAsJsonAsync("/api/Customers", new CreateCustomerCommand { Name = "Veresiye Patron", TaxNumber = "1234567890", Contacts = [new Tasko.Application.Parties.PartyContactDto { ContactType = Tasko.Domain.Enums.PartyContactType.Mobile, Value = "5551112233" }] });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var customerId = await created.Content.ReadFromJsonAsync<int>();
        var opening = await client.PostAsJsonAsync($"/api/Customers/{customerId}/opening-balance", new RecordCustomerOpeningBalanceCommand
        {
            Amount = 250m,
            Note = "Devir"
        });
        opening.StatusCode.ShouldBe(HttpStatusCode.OK);

        var profit = NetProfitCalculator.Calculate(new NetProfitRequest(80m, 10m, 20m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m)).ForQuantity(2m);
        var dashboard = await client.GetFromJsonAsync<OwnerDashboardDto>("/api/Dashboard");
        dashboard!.MarketplaceRevenue.ShouldBe(0m);
        dashboard.B2CRevenue.ShouldBe(160m);
        dashboard.ChannelDeductions.ShouldBe(profit.SealedDeduction);
        dashboard.RealNetProfit.ShouldBe(profit.NetProfit - 10m);
        dashboard.TotalCredit.ShouldBe(250m);
        dashboard.TopCreditCustomers[0].CustomerId.ShouldBe(customerId);
        dashboard.TopCreditCustomers[0].Name.ShouldBe("Veresiye Patron");
        dashboard.TopCreditCustomers[0].Phone.ShouldBe("5551112233");
        dashboard.TopCreditCustomers[0].Balance.ShouldBe(250m);

        var critical = dashboard.CriticalStocks.Single(item => item.StockCardId == soldCard.Id);
        critical.Name.ShouldBe("Demo Malzeme");
        critical.Quantity.ShouldBe(2m);
        critical.UnitCost.ShouldBe(10m);
        dashboard.CriticalStocks.ShouldNotContain(item => item.StockCardId == idleCard.Id && item.Quantity != 2m);

        var idle = dashboard.DeadStocks.Single(item => item.StockCardId == idleCard.Id);
        idle.Quantity.ShouldBe(2m);
        idle.ShelfCost.ShouldBe(8m);
        dashboard.DeadStocks.ShouldNotContain(item => item.StockCardId == soldCard.Id);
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
        var posted = await client.PostAsync($"/api/StockEntries/{id}/post", content: null);
        posted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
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
