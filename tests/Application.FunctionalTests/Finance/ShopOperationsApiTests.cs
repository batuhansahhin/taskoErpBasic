using System.Net;
using System.Net.Http.Json;
using System.Text;
using Tasko.Application.Finance.EArchive.Queries.GetEArchivePool;
using Tasko.Application.Parties.Customers.Commands.CreateCustomer;
using Tasko.Application.Sales.Returns;
using Tasko.Application.Sales.StoreSales;
using Tasko.Domain.Constants;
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

    [Test]
    public async Task StoreSaleAndItsReturnAreInvoicedOnceAndCancelLetsThemBeInvoicedAgain()
    {
        using var admin = await _factory.LoginAsAsync(Roles.Administrator);
        var lookups = await admin.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var card = lookups.StockCards[0];
        await Receive(admin, warehouseId, card.Id);
        var customer = await admin.PostAsJsonAsync("/api/Customers", new CreateCustomerCommand { Name = "Fatura Müşterisi", TaxNumber = "1234567890" });
        customer.StatusCode.ShouldBe(HttpStatusCode.Created);
        var sold = await admin.PostAsJsonAsync("/api/StoreSales", new SaveStoreSaleCommand
        {
            DocumentDate = DateOnly.FromDateTime(DateTime.UtcNow),
            WarehouseId = warehouseId,
            CustomerId = await customer.Content.ReadFromJsonAsync<int>(),
            Lines = [new StoreSaleLineInput { StockCardId = card.Id, Quantity = 3m, UnitPrice = 100m }],
            Payments = [new StoreSalePaymentInput { Method = PaymentMethod.Credit, Amount = 300m }],
            Complete = true
        });
        sold.StatusCode.ShouldBe(HttpStatusCode.Created, await sold.Content.ReadAsStringAsync());
        var sale = (await sold.Content.ReadFromJsonAsync<StoreSaleSavedDto>())!;
        var returned = await admin.PostAsJsonAsync("/api/SaleReturns", new CreateSaleReturnCommand
        {
            SaleDocumentId = sale.Id,
            Lines = [new SaleReturnLineInput { StockCardId = card.Id, Quantity = 1m }]
        });
        returned.StatusCode.ShouldBe(HttpStatusCode.OK, await returned.Content.ReadAsStringAsync());
        var returnId = (await returned.Content.ReadFromJsonAsync<SaleReturnResultDto>())!.DocumentId;

        // Satış faturalanmadan iade havuza girmez ve faturalanmaz.
        var pool = await Pool(admin, invoiced: false);
        var saleRow = pool.ShouldHaveSingleItem();
        saleRow.Id.ShouldBe(sale.Id);
        saleRow.Channel.ShouldBe("Mağaza");
        saleRow.CustomerName.ShouldBe("Fatura Müşterisi");
        saleRow.Total.ShouldBe(300m);
        (await Issue(admin, returnId)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        (await Issue(admin, sale.Id)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var returnRow = (await Pool(admin, invoiced: false)).ShouldHaveSingleItem();
        returnRow.Id.ShouldBe(returnId);
        returnRow.Channel.ShouldBe("İade");
        returnRow.SourceDocumentNo.ShouldBe(sale.DocumentNo);
        returnRow.SourceInvoiceNo.ShouldBe("EAR0009");
        returnRow.Total.ShouldBe(100m);

        var returnInvoice = await Issue(admin, returnId);
        returnInvoice.StatusCode.ShouldBe(HttpStatusCode.OK, await returnInvoice.Content.ReadAsStringAsync());
        _factory.Stub.Calls.Last().Body.ShouldNotBeNull().ShouldContain("\"referenceInvoiceNo\":\"EAR0009\"");
        (await Issue(admin, sale.Id)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // Tek fatura ve iptal yolu: satış faturası, iade faturası iptal edilmeden iptal edilmez.
        using var clerk = await _factory.LoginAsAsync(Roles.StockClerk);
        (await clerk.PostAsJsonAsync($"/api/e-archive-invoices/{sale.Id}/cancel", new { })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var blocked = await Cancel(admin, sale.Id);
        blocked.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await blocked.Content.ReadAsStringAsync()).ShouldContain("Önce iade faturalarını iptal edin");

        (await Cancel(admin, returnId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _factory.Stub.Calls.Last().Uri.ShouldEndWith("/earchive/EAR0010/cancel");
        (await Cancel(admin, returnId)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Cancel(admin, sale.Id)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // İptal edilen satış havuza döner; faturasız satışın iadesi havuzdan çıkar.
        var again = (await Pool(admin, invoiced: false)).ShouldHaveSingleItem();
        again.Id.ShouldBe(sale.Id);
        again.CancelledInvoiceNo.ShouldBe("EAR0009");
        (await Pool(admin, invoiced: true)).ShouldBeEmpty();
        (await Issue(admin, sale.Id)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Pool(admin, invoiced: true)).ShouldHaveSingleItem().InvoiceNo.ShouldBe("EAR0011");
    }

    private static async Task<List<EArchivePoolItemDto>> Pool(HttpClient client, bool invoiced) =>
        (await client.GetFromJsonAsync<List<EArchivePoolItemDto>>($"/api/e-archive-invoices?invoiced={invoiced.ToString().ToLowerInvariant()}"))!;

    private static Task<HttpResponseMessage> Issue(HttpClient client, int documentId) =>
        client.PostAsJsonAsync("/api/e-archive-invoices", new { provider = "TrendyolEFaturam", documentIds = new[] { documentId } });

    private static Task<HttpResponseMessage> Cancel(HttpClient client, int documentId) =>
        client.PostAsJsonAsync($"/api/e-archive-invoices/{documentId}/cancel", new { reason = "Hatalı fatura" });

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

    private int _next = 9;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        var uri = request.RequestUri?.ToString() ?? string.Empty;
        string number;
        lock (Calls)
        {
            Calls.Add(new EArchiveCall(uri, body));
            // Her kesilen fatura yeni numara alır (EAR0009, EAR0010...); iptal çağrısı numara tüketmez.
            number = uri.EndsWith("/cancel", StringComparison.Ordinal) ? string.Empty : $"EAR{_next++:0000}";
        }

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(number.Length == 0 ? "{}" : $"{{\"invoiceNumber\":\"{number}\"}}", Encoding.UTF8, "application/json")
        };
    }

    protected override void Dispose(bool disposing)
    {
    }

    public sealed record EArchiveCall(string Uri, string? Body);
}
