using System.Net;
using System.Net.Http.Json;
using System.Text;
using Tasko.Application.Finance.CashCloses.Queries.GetCashClose;
using Tasko.Application.Finance.EArchive.Queries.GetEArchivePool;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Sales.ChannelPrices.Commands.SaveChannelPrices;
using Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;
using Tasko.Application.Sales.Marketplace.Commands.UpsertMarketplaceMapping;
using Tasko.Application.Sales.Marketplace.Queries.GetPackingLabels;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Tasko.Infrastructure.EArchive;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

public class ShopOperationsApiTests
{
    private ShopOperationsFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new ShopOperationsFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task PackingLabelIncludesCargoCustomerAndProducts()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var card = lookups!.StockCards[0];
        await Receive(client, lookups.Warehouses[0].Id, card.Id);
        (await client.PutAsJsonAsync($"/api/products/{card.Id}/channel-prices", Prices(SalesChannel.Trendyol))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.PutAsJsonAsync("/api/MarketplaceMappings", new UpsertMarketplaceMappingCommand
        {
            StockCardId = card.Id,
            Channel = SalesChannel.Trendyol,
            ExternalSku = "TY-DEMO",
            ExternalBarcode = "TY8690000000001"
        })).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.PostAsJsonAsync("/api/MarketplaceOrders", new IngestMarketplaceOrderCommand
        {
            OrderNumber = "TY-LABEL-1",
            Channel = SalesChannel.Trendyol,
            CustomerName = "Etiket Müşterisi",
            City = "İstanbul",
            District = "Kadıköy",
            CargoTrackingCode = "KRG7788",
            Lines = [new MarketplaceOrderLineInput { ExternalBarcode = "TY8690000000001", Quantity = 1m }]
        })).StatusCode.ShouldBe(HttpStatusCode.Created);

        var labels = await client.GetFromJsonAsync<List<PackingLabelDto>>("/api/packing-labels");
        var label = labels!.Single();
        label.CargoTrackingCode.ShouldBe("KRG7788");
        label.CustomerName.ShouldBe("Etiket Müşterisi");
        label.City.ShouldBe("İstanbul");
        label.Lines.Single().Name.ShouldBe(card.Name);
        label.Lines.Single().Quantity.ShouldBe(1m);
    }

    [Test]
    public async Task CashCloseComparesCountedCashWithCollections()
    {
        using var client = await LoginAsync();
        var customer = await client.PostAsJsonAsync("/api/Customers", new { name = "Veresiye Müşteri", taxNumber = "1234567890", contacts = new[] { new { contactType = "Mobile", value = "5550001122" } } });
        customer.StatusCode.ShouldBe(HttpStatusCode.Created);
        var customerId = await customer.Content.ReadFromJsonAsync<int>();
        (await client.PostAsJsonAsync($"/api/Customers/{customerId}/opening-balance", new { amount = 100m })).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.PostAsJsonAsync($"/api/Customers/{customerId}/collections", new { amount = 40m, paymentMethod = "Cash" })).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.PostAsJsonAsync($"/api/Customers/{customerId}/collections", new { amount = 25m, paymentMethod = "Card" })).StatusCode.ShouldBe(HttpStatusCode.OK);

        var open = await client.GetFromJsonAsync<CashCloseDto>("/api/cash-closes");
        open.ShouldNotBeNull();
        open.CollectionCash.ShouldBe(40m);
        open.ExpectedCash.ShouldBe(40m);
        open.CardTotal.ShouldBe(25m);

        var closed = await client.PutAsJsonAsync("/api/cash-closes", new { countedCash = 30m });
        closed.StatusCode.ShouldBe(HttpStatusCode.OK);
        var sheet = await closed.Content.ReadFromJsonAsync<CashCloseDto>();
        sheet!.Difference.ShouldBe(-10m);
        sheet.Closed.ShouldBeTrue();
    }

    [Test]
    public async Task EArchiveIssueSealsInvoiceAndRejectsASecondCut()
    {
        using var client = await LoginAsync();
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var card = lookups!.StockCards[0];
        await Receive(client, lookups.Warehouses[0].Id, card.Id);
        (await client.PutAsJsonAsync($"/api/products/{card.Id}/channel-prices", Prices(SalesChannel.Trendyol))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.PutAsJsonAsync("/api/MarketplaceMappings", new UpsertMarketplaceMappingCommand
        {
            StockCardId = card.Id,
            Channel = SalesChannel.Trendyol,
            ExternalSku = "TY-EAR-SKU",
            ExternalBarcode = "TY-EAR-8690000000001"
        })).StatusCode.ShouldBe(HttpStatusCode.OK);
        var ingested = await client.PostAsJsonAsync("/api/MarketplaceOrders", new IngestMarketplaceOrderCommand
        {
            OrderNumber = "TY-EAR-1",
            Channel = SalesChannel.Trendyol,
            CustomerName = "Fatura Müşterisi",
            Lines = [new MarketplaceOrderLineInput { ExternalBarcode = "TY-EAR-8690000000001", Quantity = 2m }]
        });
        ingested.StatusCode.ShouldBe(HttpStatusCode.Created, await ingested.Content.ReadAsStringAsync());
        var order = await ingested.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>();
        (await client.PatchAsJsonAsync($"/api/MarketplaceOrders/{order!.Id}/status", new { status = MarketplaceOrderStatus.Shipped }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var waiting = await client.GetFromJsonAsync<List<EArchivePoolItemDto>>("/api/e-archive-invoices");
        var document = waiting!.Single(item => item.DocumentType == StockDocumentType.MarketplaceSale);
        document.IsInvoiced.ShouldBeFalse();

        var issued = await client.PostAsJsonAsync("/api/e-archive-invoices", new
        {
            provider = "TrendyolEFaturam",
            documentIds = new[] { document.Id }
        });
        var body = await issued.Content.ReadAsStringAsync();
        issued.StatusCode.ShouldBe(HttpStatusCode.OK, body);
        body.ShouldContain("EAR0009");
        _factory.Stub.Calls.Count.ShouldBe(1);
        _factory.Stub.Calls[0].Uri.ShouldContain("/integration/invoice/sellers/555001/earchive");
        _factory.Stub.Calls[0].Body.ShouldNotBeNull().ShouldContain(document.DocumentNo);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var stored = db.StockDocuments.Single(item => item.Id == document.Id);
            stored.IsInvoiced.ShouldBeTrue();
            stored.InvoiceNo.ShouldBe("EAR0009");
            stored.EArchiveProvider.ShouldBe(EArchiveProvider.TrendyolEFaturam);
        }

        var again = await client.PostAsJsonAsync("/api/e-archive-invoices", new
        {
            provider = "TrendyolEFaturam",
            documentIds = new[] { document.Id }
        });
        again.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await again.Content.ReadAsStringAsync()).ShouldContain("zaten faturalandı");
        _factory.Stub.Calls.Count.ShouldBe(1);

        var done = await client.GetFromJsonAsync<List<EArchivePoolItemDto>>("/api/e-archive-invoices?invoiced=true");
        done!.Single().InvoiceNo.ShouldBe("EAR0009");
    }

    private static SaveChannelPricesCommand Prices(SalesChannel channel)
    {
        return new SaveChannelPricesCommand
        {
            Channels =
            [
                new ChannelPriceInput { Channel = SalesChannel.Store, SalePrice = 80m, VatRate = 20m },
                new ChannelPriceInput { Channel = channel, SalePrice = 120m, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Hepsiburada, VatRate = 20m },
                new ChannelPriceInput { Channel = SalesChannel.Ciceksepeti, VatRate = 20m }
            ]
        };
    }

    private static async Task Receive(HttpClient client, int warehouseId, int stockCardId)
    {
        var received = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = DateOnly.FromDateTime(DateTime.UtcNow),
            WarehouseId = warehouseId,
            Lines = [new Tasko.Application.Inventory.StockEntries.StockEntryLineInput { StockCardId = stockCardId, Quantity = 5m, UnitCost = 10m }]
        });
        received.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = await received.Content.ReadFromJsonAsync<int>();
        (await client.PostAsync($"/api/StockEntries/{id}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private async Task<HttpClient> LoginAsync()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, AllowAutoRedirect = false });
        var response = await client.PostAsJsonAsync("/api/Users/login?useCookies=true", new { email = "administrator@localhost", password = "Administrator1!" });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return client;
    }
}

public sealed class ShopOperationsFactory : SqliteApiFactory
{
    public EArchiveStub Stub { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("EArchive:Trendyol:ApiKey", "ty-ear-key");
        builder.UseSetting("EArchive:Trendyol:ApiSecret", "ty-ear-secret");
        builder.UseSetting("EArchive:Trendyol:CompanyOrSupplierId", "555001");
        builder.ConfigureServices(services =>
        {
            services.AddHttpClient(TrendyolEArchiveProvider.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => Stub);
        });
    }
}

public sealed class EArchiveStub : HttpMessageHandler
{
    public List<EArchiveCall> Calls { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        lock (Calls)
        {
            Calls.Add(new EArchiveCall(request.RequestUri?.ToString() ?? string.Empty, body));
        }

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"invoiceNumber\":\"EAR0009\"}", Encoding.UTF8, "application/json")
        };
    }

    protected override void Dispose(bool disposing)
    {
    }

    public sealed record EArchiveCall(string Uri, string? Body);
}
