using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Finance.BankAccounts;
using Tasko.Application.Finance.Banks;
using Tasko.Application.Finance.FinanceDocuments;
using Tasko.Application.Inventory.Products.Queries.LookupProducts;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Sales.ChannelPrices.Commands.SaveChannelPrices;
using Tasko.Application.Sales.ChannelPrices.Queries.GetChannelPrices;
using Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;
using Tasko.Application.Sales.Marketplace.Commands.SetMarketplaceOrderStatus;
using Tasko.Application.Sales.Marketplace.Commands.UpsertMarketplaceMapping;
using Tasko.Application.Sales.Marketplace.Queries.GetMarketplaceSettlements;
using Tasko.Domain.Constants;
using Tasko.Domain.Enums;
using Tasko.Domain.Finance;
using Tasko.Domain.Sales;
using Tasko.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

/// <summary>
/// Sprint 8.3: kargolanan pazaryeri siparişinde kesinti (komisyon, kargo, hizmet bedeli, stopaj) masraf fişiyle
/// pazaryeri carisinden düşülür; cari bakiyesi kanal ayarından hesaplanan hakedişe eşittir.
/// </summary>
public class MarketplaceSettlementApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task ShippedOrderLeavesTheChannelSettlementOnTheMarketplaceCustomer()
    {
        using var admin = await _factory.LoginAsAsync(Roles.Administrator);
        var lookups = await admin.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var card = lookups.StockCards[0];
        await ReceiveAsync(admin, warehouseId, card.Id, 5m, 10m);
        await SaveTrendyolPriceAsync(admin, card.Id, commissionRate: 20m);
        (await admin.PutAsJsonAsync("/api/MarketplaceMappings", new UpsertMarketplaceMappingCommand
        {
            StockCardId = card.Id,
            Channel = SalesChannel.Trendyol,
            ExternalBarcode = "TY-HAK-1"
        })).StatusCode.ShouldBe(HttpStatusCode.OK);

        var order = await admin.PostAsJsonAsync("/api/MarketplaceOrders", new IngestMarketplaceOrderCommand
        {
            OrderNumber = "TY-HAK-1001",
            Channel = SalesChannel.Trendyol,
            CustomerName = "Pazaryeri Müşterisi",
            Lines = [new MarketplaceOrderLineInput { ExternalBarcode = "TY-HAK-1", Quantity = 2m }]
        });
        order.StatusCode.ShouldBe(HttpStatusCode.Created, await order.Content.ReadAsStringAsync());
        var created = (await order.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>())!;

        // Sipariş geldikten sonra değişen komisyon, bu siparişin kesintisini değiştirmez.
        await SaveTrendyolPriceAsync(admin, card.Id, commissionRate: 50m);
        (await admin.PatchAsJsonAsync($"/api/MarketplaceOrders/{created.Id}/status", new SetMarketplaceOrderStatusCommand
        {
            Status = MarketplaceOrderStatus.Shipped
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Birim: komisyon 24 + KDV 4,80 + kargo 30 + hizmet 5 + KDV 1 + stopaj (100 × %1) 1 = 65,80; ambalaj ve reklam hariç.
        const decimal deduction = 131.60m;
        const decimal settlement = 240m - deduction;
        var view = await admin.GetFromJsonAsync<MarketplaceSettlementsDto>("/api/MarketplaceSettlements");
        view!.Balances.Single(item => item.Channel == SalesChannel.Trendyol).OpenBalance.ShouldBe(settlement);
        var row = view.Orders.ShouldHaveSingleItem();
        row.SaleTotal.ShouldBe(240m);
        row.Deduction.ShouldBe(deduction);
        row.Settlement.ShouldBe(settlement);
        row.DocumentNo.ShouldBe(created.DocumentNo);

        int customerId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var expense = db.FinanceDocuments.Include(document => document.Lines).Single(document => document.DocumentType == FinanceDocumentType.Expense);
            expense.Status.ShouldBe(DocumentStatus.Posted);
            expense.TotalDebit.ShouldBe(deduction);
            expense.SourceStockDocumentId.ShouldNotBeNull();
            db.ExpenseCards.Single(item => item.Code == "PZR-KESINTI").Name.ShouldBe("Pazaryeri Kesintileri");
            customerId = db.Customers.Single(item => item.Code == "PZR-TRENDYOL").Id;
        }

        // İkinci "kargolandı" bildirimi kesintiyi tekrar yazmaz.
        await admin.PostAsJsonAsync("/api/MarketplaceOrders", new IngestMarketplaceOrderCommand
        {
            OrderNumber = "TY-HAK-1001",
            Channel = SalesChannel.Trendyol,
            CustomerName = "Pazaryeri Müşterisi",
            RemoteStatus = MarketplaceOrderStatus.Shipped,
            Lines = [new MarketplaceOrderLineInput { ExternalBarcode = "TY-HAK-1", Quantity = 2m }]
        });

        // Hakediş bankaya gelince Gelen Havale cariyi kapatır.
        var bankId = await CreateBankAccountAsync(admin);
        var collection = await admin.PostAsJsonAsync("/api/FinanceDocuments", new SaveFinanceDocumentCommand
        {
            DocumentType = FinanceDocumentType.IncomingTransfer,
            DocumentDate = DateOnly.FromDateTime(DateTime.UtcNow),
            Description = "Trendyol hakedişi",
            Lines =
            [
                new FinanceDocumentLineInput { AccountKind = FinanceAccountKind.Bank, AccountId = bankId, Side = FinanceSide.Debit, Amount = settlement, IsHeader = true },
                new FinanceDocumentLineInput { AccountKind = FinanceAccountKind.Customer, AccountId = customerId, Side = FinanceSide.Credit, Amount = settlement }
            ]
        });
        collection.StatusCode.ShouldBe(HttpStatusCode.Created, await collection.Content.ReadAsStringAsync());
        var collectionId = await collection.Content.ReadFromJsonAsync<int>();
        (await admin.PostAsync($"/api/FinanceDocuments/{collectionId}/post", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var settled = await admin.GetFromJsonAsync<MarketplaceSettlementsDto>("/api/MarketplaceSettlements?channel=Trendyol");
        settled!.Balances.ShouldHaveSingleItem().OpenBalance.ShouldBe(0m);
        settled.Orders.ShouldHaveSingleItem();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.FinanceDocuments.Count(document => document.DocumentType == FinanceDocumentType.Expense).ShouldBe(1);
        }
    }

    [Test]
    public async Task BundleOrderDeductionFollowsTheSetChannelSetting()
    {
        using var admin = await _factory.LoginAsAsync(Roles.Administrator);
        var set = (await admin.GetFromJsonAsync<List<ProductLookupDto>>("/api/products/lookup?search=8690000001401"))!.Single();
        var prices = await admin.GetFromJsonAsync<ChannelPriceListDto>($"/api/products/{set.Id}/channel-prices");
        var trendyol = prices!.Channels.Single(item => item.Channel == SalesChannel.Trendyol);
        (await admin.PutAsJsonAsync("/api/MarketplaceMappings", new UpsertMarketplaceMappingCommand
        {
            StockCardId = set.Id,
            Channel = SalesChannel.Trendyol,
            ExternalBarcode = "TY-SET-HAK"
        })).StatusCode.ShouldBe(HttpStatusCode.OK);

        var order = await admin.PostAsJsonAsync("/api/MarketplaceOrders", new IngestMarketplaceOrderCommand
        {
            OrderNumber = "TY-SET-HAK-1",
            Channel = SalesChannel.Trendyol,
            CustomerName = "Set Müşterisi",
            RemoteStatus = MarketplaceOrderStatus.Shipped,
            Lines = [new MarketplaceOrderLineInput { ExternalBarcode = "TY-SET-HAK", Quantity = 1m }]
        });
        order.StatusCode.ShouldBe(HttpStatusCode.Created, await order.Content.ReadAsStringAsync());

        var withheld = decimal.Round(NetProfitCalculator.MarketplaceWithheld(new NetProfitRequest(
            trendyol.SalePrice, 0m, trendyol.VatRate, trendyol.CommissionRate, trendyol.OutgoingShippingCost,
            trendyol.ReturnShippingCost, trendyol.ExtraLogisticsFee, trendyol.PackagingCost, trendyol.PlatformServiceFee,
            trendyol.WithholdingTaxRate, trendyol.AdCostRate, trendyol.EstimatedReturnRate, trendyol.DamageLossRate)), 2, MidpointRounding.AwayFromZero);
        var view = await admin.GetFromJsonAsync<MarketplaceSettlementsDto>("/api/MarketplaceSettlements");
        var row = view!.Orders.ShouldHaveSingleItem();
        row.SaleTotal.ShouldBe(trendyol.SalePrice);
        row.Deduction.ShouldBe(withheld);
        view.Balances.Single(item => item.Channel == SalesChannel.Trendyol).OpenBalance.ShouldBe(trendyol.SalePrice - withheld);
    }

    [Test]
    public async Task SettlementsAreForChannelsAndFinanceOnly()
    {
        using var clerk = await _factory.LoginAsAsync(Roles.StockClerk);
        (await clerk.GetAsync("/api/MarketplaceSettlements")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        using var finance = await _factory.LoginAsAsync(Roles.Finance);
        (await finance.GetAsync("/api/MarketplaceSettlements")).StatusCode.ShouldBe(HttpStatusCode.OK);

        using var channels = await _factory.LoginAsAsync(Roles.B2CManager);
        (await channels.GetAsync("/api/MarketplaceSettlements")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static async Task SaveTrendyolPriceAsync(HttpClient client, int cardId, decimal commissionRate)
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
                    CommissionRate = commissionRate,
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

    private static async Task<int> CreateBankAccountAsync(HttpClient client)
    {
        var bank = await client.PostAsJsonAsync("/api/Banks", new SaveBankCommand { Name = "Garanti", SwiftCode = "TGBATRIS" });
        bank.StatusCode.ShouldBe(HttpStatusCode.Created, await bank.Content.ReadAsStringAsync());
        var account = await client.PostAsJsonAsync("/api/BankAccounts", new SaveBankAccountCommand
        {
            Name = "Garanti Vadesiz",
            BankId = (await bank.Content.ReadFromJsonAsync<BankDto>())!.Id,
            Iban = "TR330006100519786457841326",
            AccountType = BankAccountType.Checking
        });
        account.StatusCode.ShouldBe(HttpStatusCode.Created, await account.Content.ReadAsStringAsync());
        return (await account.Content.ReadFromJsonAsync<BankAccountDto>())!.Id;
    }
}
