using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Tasko.Application.Inventory.StockCards.Commands.UpdateStockCard;
using Tasko.Application.Inventory.StockCards.Queries.GetStockCardDetail;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Parties.Customers.Commands.CreateCustomer;
using Tasko.Application.Sales.B2B.Commands.LoginB2B;
using Tasko.Application.Sales.B2B.Commands.PlaceB2BOrder;
using Tasko.Application.Sales.B2B.Queries.GetB2BCatalog;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

public class B2BPortalApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task B2BOrderRejectsMinimumAndLimitThenPostsStockAndDebt()
    {
        using var admin = await LoginAsync();
        var lookups = await admin.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var card = lookups.StockCards[0];
        await Receive(admin, warehouseId, card.Id, 5m, 10m);

        await PublishOnB2BAsync(admin, card.Id, 40m, 2);

        (await admin.PostAsJsonAsync("/api/Customers", new CreateCustomerCommand
        {
            Name = "Test Bayi",
            TaxNumber = "1234567890",
            CreditLimit = 100m,
            IsB2BDealer = true,
            DealerLoginCode = "BAYI01",
            DealerPassword = "Bayi1234"
        })).StatusCode.ShouldBe(HttpStatusCode.Created);

        using var portal = await DealerAsync("BAYI01", "Bayi1234");

        var catalog = await portal.GetFromJsonAsync<List<B2BCatalogItemDto>>("/api/b2b/catalog");
        catalog!.ShouldContain(item => item.Id == card.Id && item.B2BWholesalePrice == 40m && item.B2BMinOrderQuantity == 2 && item.Quantity == 5m);

        var belowMinimum = await portal.PostAsJsonAsync("/api/b2b/orders", new PlaceB2BOrderCommand
        {
            PaymentType = B2BPaymentType.OpenAccount,
            Lines = [new B2BOrderLine { ProductId = card.Id, Quantity = 1m }]
        });
        belowMinimum.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var overLimit = await portal.PostAsJsonAsync("/api/b2b/orders", new PlaceB2BOrderCommand
        {
            PaymentType = B2BPaymentType.OpenAccount,
            Lines = [new B2BOrderLine { ProductId = card.Id, Quantity = 4m }]
        });
        overLimit.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.StockBalances.Single(item => item.StockCardId == card.Id && item.WarehouseId == warehouseId).Quantity.ShouldBe(5m);
            db.CustomerLedgerEntries.Sum(item => item.Amount).ShouldBe(0m);
        }

        var accepted = await portal.PostAsJsonAsync("/api/b2b/orders", new PlaceB2BOrderCommand
        {
            PaymentType = B2BPaymentType.OpenAccount,
            Lines = [new B2BOrderLine { ProductId = card.Id, Quantity = 2m }]
        });
        accepted.StatusCode.ShouldBe(HttpStatusCode.Created);
        var order = await accepted.Content.ReadFromJsonAsync<B2BOrderResultDto>();
        order!.DocumentNo.ShouldStartWith("BB-");
        order.Total.ShouldBe(80m);
        order.CurrentBalance.ShouldBe(80m);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var balance = db.StockBalances.Single(item => item.StockCardId == card.Id && item.WarehouseId == warehouseId);
            balance.Quantity.ShouldBe(3m);
            balance.RowVersion.ShouldBeGreaterThan(0);
            db.StockDocuments.Single(item => item.DocumentType == StockDocumentType.B2BSale).DocumentNo.ShouldStartWith("BB-");
            db.CustomerLedgerEntries.Single(item => item.EntryType == CustomerLedgerEntryType.CreditSale).Amount.ShouldBe(80m);
        }
    }

    [Test]
    public async Task DealerSalesPriceListOverridesWholesalePriceInCatalogAndOrder()
    {
        using var admin = await LoginAsync();
        var lookups = await admin.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var card = lookups.StockCards[0];
        await Receive(admin, warehouseId, card.Id, 10m, 10m);
        await PublishOnB2BAsync(admin, card.Id, 40m, 1);

        (await admin.PostAsJsonAsync("/api/Customers", new CreateCustomerCommand
        {
            Name = "Liste Bayi",
            TaxNumber = "1234567890",
            CreditLimit = 1000m,
            IsB2BDealer = true,
            DealerLoginCode = "BAYI02",
            DealerPassword = "Bayi1234"
        })).StatusCode.ShouldBe(HttpStatusCode.Created);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var dealer = db.Customers.Single(item => item.DealerLoginCode == "BAYI02");
            var salesList = new PriceList { CompanyId = dealer.CompanyId, Code = "BAYI-SATIS", Name = "Bayi satış", Kind = PriceKind.Sales };
            salesList.Items.Add(new PriceListItem { StockCardId = card.Id, UnitPrice = 30m, DiscountRate = 10m });
            db.PriceLists.Add(salesList);
            db.SaveChanges();
            dealer.SalesPriceListId = salesList.Id;
            db.SaveChanges();
        }

        using var portal = await DealerAsync("BAYI02", "Bayi1234");
        var catalog = await portal.GetFromJsonAsync<List<B2BCatalogItemDto>>("/api/b2b/catalog");
        catalog!.Single(item => item.Id == card.Id).B2BWholesalePrice.ShouldBe(27m);

        var accepted = await portal.PostAsJsonAsync("/api/b2b/orders", new PlaceB2BOrderCommand
        {
            PaymentType = B2BPaymentType.OpenAccount,
            Lines = [new B2BOrderLine { ProductId = card.Id, Quantity = 2m }]
        });
        accepted.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await accepted.Content.ReadFromJsonAsync<B2BOrderResultDto>())!.Total.ShouldBe(54m);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.StockDocumentLines
                .Single(line => line.StockCardId == card.Id && line.StockDocument.DocumentType == StockDocumentType.B2BSale)
                .UnitPrice.ShouldBe(27m);
            db.CustomerLedgerEntries.Single(item => item.EntryType == CustomerLedgerEntryType.CreditSale).Amount.ShouldBe(54m);
        }
    }

    private static async Task PublishOnB2BAsync(HttpClient admin, int cardId, decimal price, int minimum)
    {
        var detail = await admin.GetFromJsonAsync<StockCardDetailDto>($"/api/StockCards/{cardId}");
        (await admin.PutAsJsonAsync($"/api/StockCards/{cardId}", new UpdateStockCardCommand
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
            IsPublishedOnB2B = true,
            B2BWholesalePrice = price,
            B2BMinOrderQuantity = minimum
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private async Task<HttpClient> DealerAsync(string loginCode, string password)
    {
        var portal = _factory.CreateClient();
        var login = await portal.PostAsJsonAsync("/api/b2b/login", new LoginB2BCommand
        {
            DealerLoginCode = loginCode,
            Password = password
        });
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var session = await login.Content.ReadFromJsonAsync<B2BLoginDto>();
        portal.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session!.SessionKey);
        return portal;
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
