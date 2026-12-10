using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Parties.Customers.Commands.CreateCustomer;
using Tasko.Application.Sales.ChannelPrices.Commands.SaveChannelPrices;
using Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;
using Tasko.Application.Sales.Marketplace.Commands.SetMarketplaceOrderStatus;
using Tasko.Application.Sales.Marketplace.Commands.UpsertMarketplaceMapping;
using Tasko.Application.Sales.Marketplace.Queries.GetMarketplaceSettlements;
using Tasko.Application.Sales.Returns;
using Tasko.Application.Sales.StoreSales;
using Tasko.Domain.Constants;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

/// <summary>
/// Sprint 9.1: satış belgesine bağlı iade. Stok girişi, satışın müşterisine iade alacağı, satılandan fazla iade
/// reddi; pazaryeri iadesinde kesintinin oransal geri dönüşü; kargodan sonra iptalin aynı yolu kullanması.
/// </summary>
public class SaleReturnApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task StoreSaleReturnIsLinkedLimitedToTheSaleAndCreditsTheCustomer()
    {
        using var admin = await _factory.LoginAsAsync(Roles.Administrator);
        var lookups = await admin.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var cardId = lookups.StockCards[0].Id;
        await ReceiveAsync(admin, warehouseId, cardId, 5m, 10m);
        var customer = await admin.PostAsJsonAsync("/api/Customers", new CreateCustomerCommand { Name = "İade Müşterisi", TaxNumber = "1234567890" });
        customer.StatusCode.ShouldBe(HttpStatusCode.Created);
        var customerId = await customer.Content.ReadFromJsonAsync<int>();

        var saleResponse = await admin.PostAsJsonAsync("/api/StoreSales", new SaveStoreSaleCommand
        {
            DocumentDate = DateOnly.FromDateTime(DateTime.UtcNow),
            WarehouseId = warehouseId,
            CustomerId = customerId,
            Lines = [new StoreSaleLineInput { StockCardId = cardId, Quantity = 3m, UnitPrice = 100m }],
            Payments = [new StoreSalePaymentInput { Method = PaymentMethod.Credit, Amount = 300m }],
            Complete = true
        });
        saleResponse.StatusCode.ShouldBe(HttpStatusCode.Created, await saleResponse.Content.ReadAsStringAsync());
        var sale = (await saleResponse.Content.ReadFromJsonAsync<StoreSaleSavedDto>())!;
        Stock(cardId).ShouldBe(2m);
        CustomerBalance(customerId).ShouldBe(300m);

        using var clerk = await _factory.LoginAsAsync(Roles.StockClerk);
        var sales = await clerk.GetFromJsonAsync<List<ReturnableSaleDto>>($"/api/SaleReturns/sales?search={sale.DocumentNo}");
        var listed = sales.ShouldHaveSingleItem();
        listed.Channel.ShouldBe("Mağaza");
        listed.Total.ShouldBe(300m);
        var source = await clerk.GetFromJsonAsync<SaleReturnSourceDto>($"/api/SaleReturns/sales/{sale.Id}");
        source!.CustomerName.ShouldBe("İade Müşterisi");
        var line = source.Lines.ShouldHaveSingleItem();
        line.Remaining.ShouldBe(3m);
        line.UnitPrice.ShouldBe(100m);

        var first = await clerk.PostAsJsonAsync("/api/SaleReturns", Return(sale.Id, cardId, 2m));
        first.StatusCode.ShouldBe(HttpStatusCode.OK, await first.Content.ReadAsStringAsync());
        var firstResult = (await first.Content.ReadFromJsonAsync<SaleReturnResultDto>())!;
        firstResult.DocumentNo.ShouldStartWith("IG-");
        firstResult.Credit.ShouldBe(200m);
        firstResult.CommissionRefund.ShouldBe(0m);
        Stock(cardId).ShouldBe(4m);
        CustomerBalance(customerId).ShouldBe(100m);

        // Kalan 1 adet: fazlası reddedilir, stok ve cari değişmez.
        var tooMany = await clerk.PostAsJsonAsync("/api/SaleReturns", Return(sale.Id, cardId, 2m));
        tooMany.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        Stock(cardId).ShouldBe(4m);

        // Hasarlı iade: müşteri alacağını alır, ürün stoğa girip fire ile düşer.
        var damaged = await clerk.PostAsJsonAsync("/api/SaleReturns", Return(sale.Id, cardId, 1m) with { IsDamaged = true });
        damaged.StatusCode.ShouldBe(HttpStatusCode.OK, await damaged.Content.ReadAsStringAsync());
        Stock(cardId).ShouldBe(4m);
        CustomerBalance(customerId).ShouldBe(0m);
        (await clerk.GetFromJsonAsync<List<ReturnableSaleDto>>($"/api/SaleReturns/sales?search={sale.DocumentNo}"))!.ShouldBeEmpty();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var linked = db.StockDocuments.Where(document => document.SourceDocumentId == sale.Id).ToList();
        linked.Count(document => document.DocumentType == StockDocumentType.ReturnIn).ShouldBe(2);
        linked.Count(document => document.DocumentType == StockDocumentType.WasteOut).ShouldBe(1);
        linked.ShouldAllBe(document => document.Status == DocumentStatus.Posted);
        db.CustomerLedgerEntries.Count(entry => entry.CustomerId == customerId && entry.EntryType == CustomerLedgerEntryType.ReturnCredit).ShouldBe(2);
    }

    [Test]
    public async Task MarketplaceReturnGivesBackItsShareOfTheDeductionAndCancelReturnsTheRest()
    {
        using var admin = await _factory.LoginAsAsync(Roles.Administrator);
        var lookups = await admin.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var cardId = lookups.StockCards[0].Id;
        await ReceiveAsync(admin, warehouseId, cardId, 5m, 10m);
        await SaveTrendyolPriceAsync(admin, cardId);
        (await admin.PutAsJsonAsync("/api/MarketplaceMappings", new UpsertMarketplaceMappingCommand
        {
            StockCardId = cardId,
            Channel = SalesChannel.Trendyol,
            ExternalBarcode = "TY-IADE-1"
        })).StatusCode.ShouldBe(HttpStatusCode.OK);
        var order = await admin.PostAsJsonAsync("/api/MarketplaceOrders", Order(remoteStatus: null));
        order.StatusCode.ShouldBe(HttpStatusCode.Created, await order.Content.ReadAsStringAsync());
        var created = (await order.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>())!;
        (await admin.PatchAsJsonAsync($"/api/MarketplaceOrders/{created.Id}/status", new SetMarketplaceOrderStatusCommand
        {
            Status = MarketplaceOrderStatus.Shipped
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        const decimal deduction = 131.60m;
        (await OpenBalanceAsync(admin)).ShouldBe(240m - deduction);
        Stock(cardId).ShouldBe(3m);

        int saleId;
        using (var scope = _factory.Services.CreateScope())
        {
            saleId = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().MarketplaceOrders.Single(item => item.Id == created.Id).StockDocumentId!.Value;
        }

        // 1 / 2 iade: satışın yarısı alacak, kesintinin yarısı geri döner.
        using var clerk = await _factory.LoginAsAsync(Roles.StockClerk);
        var partial = await clerk.PostAsJsonAsync("/api/SaleReturns", Return(saleId, cardId, 1m));
        partial.StatusCode.ShouldBe(HttpStatusCode.OK, await partial.Content.ReadAsStringAsync());
        var partialResult = (await partial.Content.ReadFromJsonAsync<SaleReturnResultDto>())!;
        partialResult.Credit.ShouldBe(120m);
        partialResult.CommissionRefund.ShouldBe(65.80m);
        (await OpenBalanceAsync(admin)).ShouldBe(240m - deduction - 120m + 65.80m);
        Stock(cardId).ShouldBe(4m);

        // Kargodan sonra iptal: kalan 1 adet aynı yolla döner, cari ve kesinti sıfırlanır.
        (await admin.PostAsJsonAsync("/api/MarketplaceOrders", Order(MarketplaceOrderStatus.Cancelled))).IsSuccessStatusCode.ShouldBeTrue();
        (await OpenBalanceAsync(admin)).ShouldBe(0m);
        Stock(cardId).ShouldBe(5m);

        using var scope2 = _factory.Services.CreateScope();
        var db = scope2.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.StockDocuments.Count(document => document.SourceDocumentId == saleId && document.DocumentType == StockDocumentType.ReturnIn).ShouldBe(2);
        var refunds = db.FinanceDocuments.Include(document => document.Lines)
            .Where(document => document.DocumentType == FinanceDocumentType.ExpenseRefund && document.SourceStockDocumentId == saleId)
            .ToList();
        refunds.Count.ShouldBe(2);
        refunds.Sum(document => document.TotalDebit).ShouldBe(deduction);
        db.MarketplaceOrders.Single(item => item.Id == created.Id).Status.ShouldBe(MarketplaceOrderStatus.Cancelled);
    }

    [Test]
    public async Task SaleReturnsAreForStockStaffOnly()
    {
        using var finance = await _factory.LoginAsAsync(Roles.Finance);
        (await finance.GetAsync("/api/SaleReturns/sales")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await finance.PostAsJsonAsync("/api/SaleReturns", Return(1, 1, 1m))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        using var channels = await _factory.LoginAsAsync(Roles.B2CManager);
        (await channels.GetAsync("/api/SaleReturns/sales/1")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        using var clerk = await _factory.LoginAsAsync(Roles.StockClerk);
        (await clerk.GetAsync("/api/SaleReturns/sales")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static CreateSaleReturnCommand Return(int saleId, int cardId, decimal quantity) => new()
    {
        SaleDocumentId = saleId,
        Lines = [new SaleReturnLineInput { StockCardId = cardId, Quantity = quantity }]
    };

    private static IngestMarketplaceOrderCommand Order(MarketplaceOrderStatus? remoteStatus) => new()
    {
        OrderNumber = "TY-IADE-1001",
        Channel = SalesChannel.Trendyol,
        CustomerName = "Pazaryeri Müşterisi",
        RemoteStatus = remoteStatus,
        Lines = [new MarketplaceOrderLineInput { ExternalBarcode = "TY-IADE-1", Quantity = 2m }]
    };

    private static async Task<decimal> OpenBalanceAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<MarketplaceSettlementsDto>("/api/MarketplaceSettlements"))!
            .Balances.Single(item => item.Channel == SalesChannel.Trendyol).OpenBalance;

    private decimal Stock(int cardId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return db.StockBalances.Where(balance => balance.StockCardId == cardId).AsEnumerable().Sum(balance => balance.Quantity);
    }

    private decimal CustomerBalance(int customerId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return db.CustomerLedgerEntries.Where(entry => entry.CustomerId == customerId).AsEnumerable().Sum(entry => entry.Amount);
    }

    private static async Task SaveTrendyolPriceAsync(HttpClient client, int cardId)
    {
        (await client.PutAsJsonAsync($"/api/products/{cardId}/channel-prices", new SaveChannelPricesCommand
        {
            Channels =
            [
                new ChannelPriceInput { Channel = SalesChannel.Store, SalePrice = 80m, VatRate = 20m },
                new ChannelPriceInput
                {
                    Channel = SalesChannel.Trendyol,
                    SalePrice = 120m,
                    VatRate = 20m,
                    CommissionRate = 20m,
                    OutgoingShippingCost = 30m,
                    PlatformServiceFee = 5m,
                    WithholdingTaxRate = 1m,
                    PackagingCost = 4m,
                    AdCostRate = 2m
                },
                new ChannelPriceInput { Channel = SalesChannel.Hepsiburada, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Ciceksepeti, VatRate = 20m }
            ]
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static async Task ReceiveAsync(HttpClient client, int warehouseId, int stockCardId, decimal quantity, decimal unitCost)
    {
        var received = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = DateOnly.FromDateTime(DateTime.UtcNow),
            WarehouseId = warehouseId,
            Lines = [new Tasko.Application.Inventory.StockEntries.StockEntryLineInput { StockCardId = stockCardId, Quantity = quantity, UnitCost = unitCost }]
        });
        received.StatusCode.ShouldBe(HttpStatusCode.Created, await received.Content.ReadAsStringAsync());
        var id = await received.Content.ReadFromJsonAsync<int>();
        (await client.PostAsync($"/api/StockEntries/{id}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }
}
