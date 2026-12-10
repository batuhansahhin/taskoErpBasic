using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Dashboard.Queries.GetOwnerDashboard;
using Tasko.Application.Inventory.Products.Queries.LookupProducts;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Sales.ChannelPrices.Commands.SaveChannelPrices;
using Tasko.Application.Sales.ChannelPrices.Queries.GetChannelPrices;
using Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;
using Tasko.Application.Sales.Marketplace.Commands.SetMarketplaceOrderStatus;
using Tasko.Application.Sales.Marketplace.Commands.UpsertMarketplaceMapping;
using Tasko.Domain.Enums;
using Tasko.Domain.Sales;
using Tasko.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

public class MarketplaceOrderApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task MappedSalePostsProfitCutsStockAndUpdatesMarketplaceRevenue()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var card = lookups.StockCards[0];

        await Receive(client, warehouseId, card.Id, 5m, 10m);
        (await client.PutAsJsonAsync($"/api/products/{card.Id}/channel-prices", new SaveChannelPricesCommand
        {
            Channels =
            [
                new ChannelPriceInput { Channel = SalesChannel.Store, SalePrice = 80m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Trendyol, SalePrice = 120m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Hepsiburada, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Ciceksepeti, VatRate = 20m }
            ]
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var mapped = await client.PutAsJsonAsync("/api/MarketplaceMappings", new UpsertMarketplaceMappingCommand
        {
            StockCardId = card.Id,
            Channel = SalesChannel.Trendyol,
            ExternalSku = "TY-DEMO",
            ExternalBarcode = "TY8690000000001"
        });
        mapped.StatusCode.ShouldBe(HttpStatusCode.OK);

        long rowVersion;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            rowVersion = db.StockBalances.Single(item => item.StockCardId == card.Id).RowVersion;
        }

        var sale = await client.PostAsJsonAsync("/api/MarketplaceOrders", new IngestMarketplaceOrderCommand
        {
            OrderNumber = "TY-1001",
            Channel = SalesChannel.Trendyol,
            CustomerName = "Pazaryeri Müşterisi",
            City = "İstanbul",
            District = "Kadıköy",
            CargoTrackingCode = "KRG1001",
            Lines = [new MarketplaceOrderLineInput { ExternalBarcode = "TY8690000000001", Quantity = 2m }]
        });
        sale.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = await sale.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>();
        created!.DocumentNo.ShouldStartWith("PZ-");
        created.Total.ShouldBe(240m);
        created.Status.ShouldBe(MarketplaceOrderStatus.New);

        var expected = NetProfitCalculator.Calculate(new NetProfitRequest(120m, 10m, 20m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m)).ForQuantity(2m);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var balance = db.StockBalances.Single(item => item.StockCardId == card.Id);
            balance.Quantity.ShouldBe(5m);
            balance.RowVersion.ShouldBe(rowVersion);
            var document = db.StockDocuments.Single(item => item.DocumentType == StockDocumentType.MarketplaceSale);
            document.Status.ShouldBe(DocumentStatus.Draft);
            var line = db.StockDocumentLines.Single(item => item.StockDocumentId == document.Id);
            line.ChannelDeductionSnapshot.ShouldBe(expected.SealedDeduction);
            line.NetProfitSnapshot.ShouldBe(expected.NetProfit);
            line.UnitCost.ShouldBe(10m);
            db.MarketplaceStockSyncs.Count().ShouldBe(0);
        }

        var waiting = await client.GetFromJsonAsync<OwnerDashboardDto>("/api/Dashboard");
        waiting!.MarketplaceRevenue.ShouldBe(0m);

        var rejected = await client.PostAsJsonAsync("/api/MarketplaceOrders", new IngestMarketplaceOrderCommand
        {
            OrderNumber = "TY-1002",
            Channel = SalesChannel.Trendyol,
            CustomerName = "Pazaryeri Müşterisi",
            Lines = [new MarketplaceOrderLineInput { ExternalBarcode = "TY8690000000001", Quantity = 5m }]
        });
        rejected.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        (await client.PatchAsJsonAsync($"/api/MarketplaceOrders/{created.Id}/status", new SetMarketplaceOrderStatusCommand
        {
            Status = MarketplaceOrderStatus.Packed
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.StockBalances.Single(item => item.StockCardId == card.Id).Quantity.ShouldBe(5m);
            db.StockDocuments.Single(item => item.DocumentType == StockDocumentType.MarketplaceSale).Status.ShouldBe(DocumentStatus.Draft);
        }

        (await client.PatchAsJsonAsync($"/api/MarketplaceOrders/{created.Id}/status", new SetMarketplaceOrderStatusCommand
        {
            Status = MarketplaceOrderStatus.Shipped
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var balance = db.StockBalances.Single(item => item.StockCardId == card.Id);
            balance.Quantity.ShouldBe(3m);
            balance.RowVersion.ShouldBeGreaterThan(rowVersion);
            db.StockDocuments.Single(item => item.DocumentType == StockDocumentType.MarketplaceSale).Status.ShouldBe(DocumentStatus.Posted);
            db.MarketplaceStockSyncs.Single(item => item.StockCardId == card.Id).Quantity.ShouldBe(3m);
        }

        var dashboard = await client.GetFromJsonAsync<OwnerDashboardDto>("/api/Dashboard");
        dashboard!.MarketplaceRevenue.ShouldBe(240m);
        dashboard.RealNetProfit.ShouldBe(expected.NetProfit);

        var cancelled = await client.PostAsJsonAsync("/api/MarketplaceOrders", new IngestMarketplaceOrderCommand
        {
            OrderNumber = "TY-1001",
            Channel = SalesChannel.Trendyol,
            CustomerName = "Pazaryeri Müşterisi",
            RemoteStatus = MarketplaceOrderStatus.Cancelled,
            Lines = [new MarketplaceOrderLineInput { ExternalBarcode = "TY8690000000001", Quantity = 2m }]
        });
        cancelled.StatusCode.ShouldBe(HttpStatusCode.Created);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.StockBalances.Single(item => item.StockCardId == card.Id).Quantity.ShouldBe(5m);
            db.StockDocuments.Count(item => item.DocumentType == StockDocumentType.MarketplaceSale).ShouldBe(1);
            db.StockDocuments.Count(item => item.DocumentType == StockDocumentType.ReturnIn).ShouldBe(1);
            db.MarketplaceOrders.Single(item => item.OrderNumber == "TY-1001").Status.ShouldBe(MarketplaceOrderStatus.Cancelled);
        }
    }

    [Test]
    public async Task BundleOrderDeductsComponentsAndSealsSetProfit()
    {
        using var client = await LoginAsync();
        var found = await client.GetFromJsonAsync<List<ProductLookupDto>>("/api/products/lookup?search=8690000001401");
        var set = found!.Single();
        var prices = await client.GetFromJsonAsync<ChannelPriceListDto>($"/api/products/{set.Id}/channel-prices");
        var trendyol = prices!.Channels.Single(item => item.Channel == SalesChannel.Trendyol);

        (await client.PutAsJsonAsync("/api/MarketplaceMappings", new UpsertMarketplaceMappingCommand
        {
            StockCardId = set.Id,
            Channel = SalesChannel.Trendyol,
            ExternalBarcode = "TY-SET-1401"
        })).StatusCode.ShouldBe(HttpStatusCode.OK);

        var sale = await client.PostAsJsonAsync("/api/MarketplaceOrders", new IngestMarketplaceOrderCommand
        {
            OrderNumber = "TY-SET-1",
            Channel = SalesChannel.Trendyol,
            CustomerName = "Set Müşterisi",
            Lines = [new MarketplaceOrderLineInput { ExternalBarcode = "TY-SET-1401", Quantity = 1m }]
        });
        sale.StatusCode.ShouldBe(HttpStatusCode.Created, await sale.Content.ReadAsStringAsync());
        var created = await sale.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>();
        (await client.PatchAsJsonAsync($"/api/MarketplaceOrders/{created!.Id}/status", new SetMarketplaceOrderStatusCommand
        {
            Status = MarketplaceOrderStatus.Shipped
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var expected = NetProfitCalculator.Calculate(new NetProfitRequest(
            trendyol.SalePrice,
            20m,
            trendyol.VatRate,
            trendyol.CommissionRate,
            trendyol.OutgoingShippingCost,
            trendyol.ReturnShippingCost,
            trendyol.ExtraLogisticsFee,
            trendyol.PackagingCost,
            trendyol.PlatformServiceFee,
            trendyol.WithholdingTaxRate,
            trendyol.AdCostRate,
            trendyol.EstimatedReturnRate,
            trendyol.DamageLossRate)).ForQuantity(1m);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var document = db.StockDocuments.Single(item => item.DocumentType == StockDocumentType.MarketplaceSale);
        document.DocumentNo.ShouldStartWith("PZ-");
        var lines = db.StockDocumentLines.Where(item => item.StockDocumentId == document.Id).ToList();
        lines.Count.ShouldBe(3);
        lines.Sum(item => item.NetProfitSnapshot).ShouldBe(expected.NetProfit);
        lines.ShouldNotContain(item => item.StockCardId == set.Id);
        db.StockBalances.Single(item => item.StockCardId == lines[0].StockCardId).Quantity.ShouldBe(39m);
        db.MarketplaceStockSyncs.Count().ShouldBe(3);

        var dashboard = await client.GetFromJsonAsync<OwnerDashboardDto>("/api/Dashboard");
        dashboard!.MarketplaceRevenue.ShouldBe(trendyol.SalePrice);
    }

    /// <summary>
    /// Sprint 8.1: kargolanan pazaryeri siparişi ortak satış yolundan o pazaryerinin carisine borç yazılır
    /// (tahsilat yok); tekrar bildirim ikinci kez yazmaz; kargodan sonra gelen iptal aynı tutarı geri alır.
    /// </summary>
    [Test]
    public async Task ShippedMarketplaceOrdersPostSaleToTheMarketplaceCustomer()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var card = lookups.StockCards[0];
        await Receive(client, warehouseId, card.Id, 5m, 10m);
        foreach (var (channel, barcode) in new[] { (SalesChannel.Trendyol, "TY-LEDGER-1"), (SalesChannel.Hepsiburada, "HB-LEDGER-1") })
        {
            (await client.PutAsJsonAsync("/api/MarketplaceMappings", new UpsertMarketplaceMappingCommand
            {
                StockCardId = card.Id,
                Channel = channel,
                ExternalBarcode = barcode
            })).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var trendyol = await IngestAsync(client, SalesChannel.Trendyol, "TY-2001", "TY-LEDGER-1", 2m, 120m, remoteStatus: null);
        Ledger("PZR-TRENDYOL").ShouldBeEmpty();

        (await client.PatchAsJsonAsync($"/api/MarketplaceOrders/{trendyol.Id}/status", new SetMarketplaceOrderStatusCommand
        {
            Status = MarketplaceOrderStatus.Shipped
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.PatchAsJsonAsync($"/api/MarketplaceOrders/{trendyol.Id}/status", new SetMarketplaceOrderStatusCommand
        {
            Status = MarketplaceOrderStatus.Shipped
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var sale = Ledger("PZR-TRENDYOL").ShouldHaveSingleItem();
        sale.EntryType.ShouldBe(CustomerLedgerEntryType.CreditSale);
        sale.Amount.ShouldBe(240m);
        sale.DocumentNo.ShouldBe(trendyol.DocumentNo);

        await IngestAsync(client, SalesChannel.Hepsiburada, "HB-3001", "HB-LEDGER-1", 1m, 100m, MarketplaceOrderStatus.Shipped);
        await IngestAsync(client, SalesChannel.Hepsiburada, "HB-3001", "HB-LEDGER-1", 1m, 100m, MarketplaceOrderStatus.Shipped);
        Ledger("PZR-HEPSIBURADA").ShouldHaveSingleItem().Amount.ShouldBe(100m);

        await IngestAsync(client, SalesChannel.Trendyol, "TY-2001", "TY-LEDGER-1", 2m, 120m, MarketplaceOrderStatus.Cancelled);
        var afterCancel = Ledger("PZR-TRENDYOL");
        afterCancel.Count.ShouldBe(2);
        afterCancel[1].EntryType.ShouldBe(CustomerLedgerEntryType.ReturnCredit);
        afterCancel.Sum(entry => entry.Amount).ShouldBe(0m);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Customers.Count(customer => customer.Code.StartsWith("PZR-")).ShouldBe(2);
        db.FinanceDocuments.Count().ShouldBe(0);
    }

    /// <summary>Sipariş kargolama ve pazaryeri siparişi alma yalnız Yönetici ve B2C rolündedir.</summary>
    [Test]
    public async Task StockClerkCannotIngestOrShipMarketplaceOrders()
    {
        using var clerk = await _factory.LoginAsAsync("StockClerk");
        (await clerk.PostAsJsonAsync("/api/MarketplaceOrders", new IngestMarketplaceOrderCommand
        {
            OrderNumber = "TY-403",
            Channel = SalesChannel.Trendyol,
            CustomerName = "Yetkisiz",
            Lines = [new MarketplaceOrderLineInput { ExternalBarcode = "TY-403", Quantity = 1m }]
        })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await clerk.PatchAsJsonAsync("/api/MarketplaceOrders/1/status", new SetMarketplaceOrderStatusCommand
        {
            Status = MarketplaceOrderStatus.Shipped
        })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static async Task<MarketplaceOrderResultDto> IngestAsync(
        HttpClient client, SalesChannel channel, string orderNumber, string barcode, decimal quantity, decimal unitPrice, MarketplaceOrderStatus? remoteStatus)
    {
        var response = await client.PostAsJsonAsync("/api/MarketplaceOrders", new IngestMarketplaceOrderCommand
        {
            OrderNumber = orderNumber,
            Channel = channel,
            CustomerName = "Pazaryeri Müşterisi",
            RemoteStatus = remoteStatus,
            Lines = [new MarketplaceOrderLineInput { ExternalBarcode = barcode, Quantity = quantity, UnitPrice = unitPrice }]
        });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>())!;
    }

    private List<Tasko.Domain.Entities.CustomerLedgerEntry> Ledger(string customerCode)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return db.CustomerLedgerEntries
            .Where(entry => db.Customers.Any(customer => customer.Id == entry.CustomerId && customer.Code == customerCode))
            .OrderBy(entry => entry.Id)
            .ToList();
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
