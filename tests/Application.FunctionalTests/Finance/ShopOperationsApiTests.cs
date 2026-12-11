using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Tasko.Application.Finance.EArchive.Commands.IssueEArchiveInvoices;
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
using Tasko.Domain.Entities;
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
        var sent = _factory.Stub.Calls[0].Body.ShouldNotBeNull();
        sent.ShouldContain(document.DocumentNo);
        sent.ShouldContain("\"receiverTaxNumber\":\"11111111111\"");
        sent.ShouldContain("\"webAddress\":\"https://www.trendyol.com\"");
        sent.ShouldContain("\"paymentMethod\":\"ODEMEARACISI\"");
        sent.ShouldContain("\"carrierTaxNumber\":null");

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

    [Test]
    public async Task StorefrontInvoiceCarriesInternetSaleDetailsAndNeedsUrlAndCarrierTaxNumber()
    {
        using var client = await LoginAsync();
        var documentId = await ShippedSaleAsync(client, "TY-EAR-WEB");
        int carrierId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var order = db.MarketplaceOrders.Single(item => item.StockDocumentId == documentId);
            var carrier = new Carrier { CompanyId = order.CompanyId, Name = "Deneme Kargo" };
            db.Carriers.Add(carrier);
            await db.SaveChangesAsync();
            // Vitrin siparişi gibi: kargolu, kartla ödenmiş, kurumsal faturalı.
            order.Channel = SalesChannel.B2C;
            order.DeliveryMethod = DeliveryMethod.Cargo;
            order.CarrierId = carrier.Id;
            order.PaymentMethod = "Kredi Kartı";
            order.SaleRecordedAt = new DateTimeOffset(2026, 12, 5, 22, 30, 0, TimeSpan.Zero);
            order.TaxId = "9876543210";
            await db.SaveChangesAsync();
            carrierId = carrier.Id;
        }

        (await IssueResult(client, documentId)).Error.ShouldNotBeNull().ShouldContain("vitrin web adresi");

        var parameters = (await client.GetFromJsonAsync<JsonObject>("/api/B2CAdmin/system-parameters"))!;
        parameters["storefrontUrl"] = "ftp://magaza";
        (await client.PutAsJsonAsync("/api/B2CAdmin/system-parameters", parameters)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        parameters["storefrontUrl"] = "https://www.deneme-magaza.com.tr";
        (await client.PutAsJsonAsync("/api/B2CAdmin/system-parameters", parameters)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await IssueResult(client, documentId)).Error.ShouldNotBeNull().ShouldContain("Deneme Kargo taşıyıcısının VKN/TCKN");
        _factory.Stub.Calls.ShouldBeEmpty();
        var failed = (await PoolByStatus(client, "Failed")).ShouldHaveSingleItem();
        failed.Error.ShouldNotBeNull().ShouldContain("VKN/TCKN");
        failed.ReceiverTaxNumber.ShouldBe("9876543210");
        failed.ReceiverTaxNumberMissing.ShouldBeFalse();

        (await client.PutAsJsonAsync($"/api/B2CAdmin/carriers/{carrierId}", new { id = carrierId, name = "Deneme Kargo", taxNumber = "12AB", isActive = true }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.PutAsJsonAsync($"/api/B2CAdmin/carriers/{carrierId}", new { id = carrierId, name = "Deneme Kargo", taxNumber = "1234567890", isActive = true }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        (await IssueResult(client, documentId)).Success.ShouldBeTrue();
        (await PoolByStatus(client, "Failed")).ShouldBeEmpty();
        var sent = _factory.Stub.Calls.ShouldHaveSingleItem().Body.ShouldNotBeNull();
        sent.ShouldContain("\"receiverTaxNumber\":\"9876543210\"");
        sent.ShouldContain("\"webAddress\":\"https://www.deneme-magaza.com.tr\"");
        sent.ShouldContain("\"paymentMethod\":\"KREDIKARTI/BANKAKARTI\"");
        // Ödeme anı Türkiye saatiyle ertesi gün (UTC 22:30 = 01:30).
        sent.ShouldContain("\"paymentDate\":\"2026-12-06\"");
        sent.ShouldContain("\"carrierName\":\"Deneme Kargo\"");
        sent.ShouldContain("\"carrierTaxNumber\":\"1234567890\"");
        sent.ShouldContain("\"note\":\"Bu sat");
    }

    [Test]
    public async Task PoolFlagsSalesNotInvoicedWithinSevenDaysOfDelivery()
    {
        using var client = await LoginAsync();
        var documentId = await ShippedSaleAsync(client, "TY-EAR-LATE");
        (await Pool(client, invoiced: false)).Single(item => item.Id == documentId).IsOverdue.ShouldBeFalse();

        var shippedAt = DateTimeOffset.UtcNow.AddDays(-10);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var document = db.StockDocuments.Single(item => item.Id == documentId);
            db.Entry(document).Property(item => item.PostedAt).CurrentValue = shippedAt;
            await db.SaveChangesAsync();
        }

        var late = (await Pool(client, invoiced: false)).Single(item => item.Id == documentId);
        late.IsOverdue.ShouldBeTrue();
        late.InvoiceDueDate.ShouldBe(DateOnly.FromDateTime(shippedAt.ToOffset(TimeSpan.FromHours(3)).DateTime).AddDays(7));
    }

    /// <summary>Trendyol siparişi alır, kargolar ve havuzdaki satış belgesinin kimliğini döndürür.</summary>
    private async Task<int> ShippedSaleAsync(HttpClient client, string orderNumber)
    {
        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var card = lookups!.StockCards[0];
        await Receive(client, lookups.Warehouses[0].Id, card.Id);
        (await client.PutAsJsonAsync($"/api/products/{card.Id}/channel-prices", Prices(SalesChannel.Trendyol))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.PutAsJsonAsync("/api/MarketplaceMappings", new UpsertMarketplaceMappingCommand
        {
            StockCardId = card.Id,
            Channel = SalesChannel.Trendyol,
            ExternalSku = $"{orderNumber}-SKU",
            ExternalBarcode = $"{orderNumber}-BARKOD"
        })).StatusCode.ShouldBe(HttpStatusCode.OK);
        var ingested = await client.PostAsJsonAsync("/api/MarketplaceOrders", new IngestMarketplaceOrderCommand
        {
            OrderNumber = orderNumber,
            Channel = SalesChannel.Trendyol,
            CustomerName = "Fatura Müşterisi",
            Lines = [new MarketplaceOrderLineInput { ExternalBarcode = $"{orderNumber}-BARKOD", Quantity = 1m }]
        });
        ingested.StatusCode.ShouldBe(HttpStatusCode.Created, await ingested.Content.ReadAsStringAsync());
        var order = await ingested.Content.ReadFromJsonAsync<MarketplaceOrderResultDto>();
        (await client.PatchAsJsonAsync($"/api/MarketplaceOrders/{order!.Id}/status", new { status = MarketplaceOrderStatus.Shipped }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var scope = _factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().MarketplaceOrders.Single(item => item.Id == order.Id).StockDocumentId!.Value;
    }

    [Test]
    public async Task OneFailingDocumentDoesNotStopTheOthersAndEttnIsSentOnce()
    {
        using var client = await LoginAsync();
        var good = await ShippedSaleAsync(client, "TY-EAR-OK");
        var bad = await ShippedSaleAsync(client, "TY-EAR-BAD");
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            // Vitrin web adresi kayıtlı değil: bu belge hata vermeli.
            var order = db.MarketplaceOrders.Single(item => item.StockDocumentId == bad);
            order.Channel = SalesChannel.B2C;
            order.DeliveryMethod = DeliveryMethod.StorePickup;
            await db.SaveChangesAsync();
        }

        var response = await client.PostAsJsonAsync("/api/e-archive-invoices", new { provider = "TrendyolEFaturam", documentIds = new[] { good, bad } });
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var results = (await response.Content.ReadFromJsonAsync<List<IssuedEArchiveInvoiceDto>>())!;
        var ok = results.Single(item => item.DocumentId == good);
        ok.Success.ShouldBeTrue();
        ok.Ettn.ShouldNotBeNull();
        ok.PdfUrl.ShouldBe($"https://pdf.example/{ok.InvoiceNo}.pdf");
        results.Single(item => item.DocumentId == bad).Success.ShouldBeFalse();
        _factory.Stub.Calls.ShouldHaveSingleItem().Body.ShouldNotBeNull().ShouldContain($"\"ettn\":\"{ok.Ettn}\"");

        var counts = (await client.GetFromJsonAsync<EArchivePoolCountsDto>("/api/e-archive-invoices/counts"))!;
        counts.ShouldBe(new EArchivePoolCountsDto(0, 1, 1));
        var issued = (await PoolByStatus(client, "Issued")).ShouldHaveSingleItem();
        issued.Ettn.ShouldBe(ok.Ettn);
        issued.PdfUrl.ShouldBe(ok.PdfUrl);
        issued.ReceiverTaxNumberMissing.ShouldBeTrue();
        (await PoolByStatus(client, "Failed")).ShouldHaveSingleItem().Id.ShouldBe(bad);

        // Hatalı belge düzelince yeniden denenir ve "Hata" sekmesinden çıkar.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.MarketplaceOrders.Single(item => item.StockDocumentId == bad).Channel = SalesChannel.Hepsiburada;
            await db.SaveChangesAsync();
        }

        (await IssueResult(client, bad)).Success.ShouldBeTrue();
        (await client.GetFromJsonAsync<EArchivePoolCountsDto>("/api/e-archive-invoices/counts")).ShouldBe(new EArchivePoolCountsDto(0, 2, 0));
    }

    [Test]
    public async Task ProviderKeyNeedsEveryFieldAndAnHttpsAddress()
    {
        using var client = await LoginAsync();
        var empty = await client.PutAsJsonAsync("/api/e-archive-invoices/credentials", new { provider = "TrendyolEFaturam", baseUrl = "", apiKey = "", apiSecret = "", companyOrSupplierId = "" });
        empty.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = (await empty.Content.ReadFromJsonAsync<JsonObject>())!["errors"]!.AsObject();
        errors.Select(item => item.Key).ShouldBe(["BaseUrl", "ApiKey", "ApiSecret", "CompanyOrSupplierId"], ignoreOrder: true);
        errors["BaseUrl"]!.ToJsonString().ShouldContain("zorunludur");
        (await client.PutAsJsonAsync("/api/e-archive-invoices/credentials", new { provider = "Qnb", baseUrl = "http://qnb.example", apiKey = "k", apiSecret = "s", companyOrSupplierId = "1" }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var scope = _factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().EArchiveCredentials.Count().ShouldBe(0);
    }

    [Test]
    public async Task PoolCountsNeedTheFinanceRole()
    {
        using var clerk = await _factory.LoginAsAsync(Roles.StockClerk);
        (await clerk.GetAsync("/api/e-archive-invoices/counts")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task UploadedInvoicePdfLinksTheSaleOpensWithoutLoginAndShowsInStorefrontTracking()
    {
        using var client = await LoginAsync();
        var documentId = await ShippedSaleAsync(client, "TY-MAN-OK");
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var order = db.MarketplaceOrders.Single(item => item.StockDocumentId == documentId);
            order.Channel = SalesChannel.B2C;
            order.DeliveryMethod = DeliveryMethod.StorePickup;
            order.Phone = "0555 111 22 33";
            order.InvoiceType = "Kurumsal";
            order.CompanyTitle = "Deneme Ltd.";
            order.TaxId = "1234567890";
            await db.SaveChangesAsync();
        }

        var details = (await client.GetFromJsonAsync<JsonObject>($"/api/e-archive-invoices/{documentId}/details"))!;
        details["receiverKind"]!.GetValue<string>().ShouldBe("Kurumsal");
        details["receiverName"]!.GetValue<string>().ShouldBe("Deneme Ltd.");
        details["receiverTaxNumber"]!.GetValue<string>().ShouldBe("1234567890");
        var line = details["lines"]!.AsArray().ShouldHaveSingleItem()!;
        // Kanal satış satırı KDV oranını taşır (kanal fiyatında %20); fatura bu orandan kesilir.
        line["vatRate"]!.GetValue<decimal>().ShouldBe(20m);
        // Vitrin adresi kayıtlı değil: kullanıcı faturayı kesmeden önce uyarılır.
        details["warning"]!.GetValue<string>().ShouldContain("vitrin web adresi");

        var ettn = Guid.NewGuid();
        var uploaded = await Attach(client, documentId, "ABC2026000000123", PdfBytes, ettn.ToString());
        uploaded.StatusCode.ShouldBe(HttpStatusCode.OK, await uploaded.Content.ReadAsStringAsync());
        var link = (await uploaded.Content.ReadFromJsonAsync<JsonObject>())!["pdfUrl"]!.GetValue<string>();
        link.ShouldStartWith("/api/e-archive-invoices/pdf/");

        var issued = (await PoolByStatus(client, "Issued")).ShouldHaveSingleItem();
        issued.InvoiceNo.ShouldBe("ABC2026000000123");
        issued.Ettn.ShouldBe(ettn);
        issued.PdfUrl.ShouldBe(link);
        _factory.Stub.Calls.ShouldBeEmpty();

        using var anonymous = _factory.CreateClient();
        var pdf = await anonymous.GetAsync(link);
        pdf.StatusCode.ShouldBe(HttpStatusCode.OK);
        pdf.Content.Headers.ContentType!.MediaType.ShouldBe("application/pdf");
        (await pdf.Content.ReadAsByteArrayAsync()).ShouldBe(PdfBytes);
        (await anonymous.GetAsync("/api/e-archive-invoices/pdf/" + new string('a', 64))).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var tracking = await anonymous.PostAsJsonAsync("/api/Storefront/track-order", new { orderNumber = "TY-MAN-OK", phone = "05551112233" });
        tracking.StatusCode.ShouldBe(HttpStatusCode.OK, await tracking.Content.ReadAsStringAsync());
        var tracked = (await tracking.Content.ReadFromJsonAsync<JsonObject>())!;
        tracked["invoiceNo"]!.GetValue<string>().ShouldBe("ABC2026000000123");
        tracked["invoicePdfUrl"]!.GetValue<string>().ShouldBe(link);

        // Aynı belgeye ikinci fatura bağlanmaz; iptal linki kapatır ve belgeyi havuza geri bırakır.
        (await Attach(client, documentId, "ABC2026000000124", PdfBytes)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Cancel(client, documentId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await anonymous.GetAsync(link)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await PoolByStatus(client, "Pending")).ShouldHaveSingleItem().Id.ShouldBe(documentId);
        _factory.Files.Count.ShouldBe(0);
    }

    [Test]
    public async Task UploadNeedsARealPdfAValidUniqueInvoiceNumberAndTheFinanceRole()
    {
        using var client = await LoginAsync();
        var first = await ShippedSaleAsync(client, "TY-MAN-A");
        var second = await ShippedSaleAsync(client, "TY-MAN-B");

        (await Attach(client, first, "ABC2026000000001", "MZ fake exe"u8.ToArray())).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Attach(client, first, "12345", PdfBytes)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Attach(client, first, "ABC2026000000001", PdfBytes, "not-a-uuid")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Attach(client, first, "abc2026000000001", PdfBytes)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var duplicate = await Attach(client, second, "ABC2026000000001", PdfBytes);
        duplicate.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await duplicate.Content.ReadAsStringAsync()).ShouldContain("başka bir belgeye bağlı");
        _factory.Files.Count.ShouldBe(1);

        using var clerk = await _factory.LoginAsAsync(Roles.StockClerk);
        (await Attach(clerk, second, "ABC2026000000002", PdfBytes)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await clerk.GetAsync($"/api/e-archive-invoices/{second}/details")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task UnverifiedProvidersAreClosedUntilEnabled()
    {
        await using var plain = new SqliteApiFactory();
        using var client = await plain.LoginAsAsync(Roles.Administrator);
        (await client.GetFromJsonAsync<List<JsonObject>>("/api/e-archive-invoices/credentials")).ShouldNotBeNull().ShouldBeEmpty();
        var save = await client.PutAsJsonAsync("/api/e-archive-invoices/credentials", new { provider = "Parasut", baseUrl = "https://api.example", apiKey = "k", apiSecret = "s", companyOrSupplierId = "1" });
        save.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await save.Content.ReadAsStringAsync()).ShouldContain("henüz doğrulanmadı");
        var issue = await client.PostAsJsonAsync("/api/e-archive-invoices", new { provider = "TrendyolEFaturam", documentIds = new[] { 1 } });
        issue.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await issue.Content.ReadAsStringAsync()).ShouldContain("henüz doğrulanmadı");
    }

    private static readonly byte[] PdfBytes = "%PDF-1.4\n%deneme fatura\n%%EOF\n"u8.ToArray();

    private static async Task<HttpResponseMessage> Attach(HttpClient client, int documentId, string invoiceNo, byte[] file, string? ettn = null)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(invoiceNo), "invoiceNo");
        form.Add(new StringContent("2026-12-11"), "invoiceDate");
        if (ettn is not null)
        {
            form.Add(new StringContent(ettn), "ettn");
        }

        var content = new ByteArrayContent(file);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/pdf");
        form.Add(content, "file", "fatura.pdf");
        return await client.PostAsync($"/api/e-archive-invoices/{documentId}/external-invoice", form);
    }

    private static async Task<IssuedEArchiveInvoiceDto> IssueResult(HttpClient client, int documentId)
    {
        var response = await Issue(client, documentId);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<List<IssuedEArchiveInvoiceDto>>())!.ShouldHaveSingleItem();
    }

    private static async Task<List<EArchivePoolItemDto>> PoolByStatus(HttpClient client, string status) =>
        (await client.GetFromJsonAsync<List<EArchivePoolItemDto>>($"/api/e-archive-invoices?status={status}"))!;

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

/// <summary>Otomatik e-arşiv sağlayıcıları açık fabrika (stub'lı sözleşme testleri için).</summary>
public class EArchiveEnabledFactory : SqliteApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("EArchive:EnabledProviders:0", "TrendyolEFaturam");
        builder.UseSetting("EArchive:EnabledProviders:1", "Qnb");
        builder.UseSetting("EArchive:EnabledProviders:2", "Parasut");
    }
}

public sealed class ShopOperationsFactory : EArchiveEnabledFactory
{
    public EArchiveStub Stub { get; } = new();

    public InMemoryInvoiceFileStore Files { get; } = new();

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
            services.AddSingleton<Tasko.Application.Common.Interfaces.IInvoiceFileStore>(Files);
        });
    }
}

public sealed class InMemoryInvoiceFileStore : Tasko.Application.Common.Interfaces.IInvoiceFileStore
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte[]> _files = new();

    public int Count => _files.Count;

    public async Task SaveAsync(int companyId, string token, Stream content, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        _files[$"{companyId}/{token}"] = buffer.ToArray();
    }

    public Task<Stream?> OpenAsync(int companyId, string token, CancellationToken cancellationToken) =>
        Task.FromResult<Stream?>(_files.TryGetValue($"{companyId}/{token}", out var bytes) ? new MemoryStream(bytes) : null);

    public Task DeleteAsync(int companyId, string token, CancellationToken cancellationToken)
    {
        _files.TryRemove($"{companyId}/{token}", out _);
        return Task.CompletedTask;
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
            Content = new StringContent(number.Length == 0 ? "{}" : $"{{\"invoiceNumber\":\"{number}\",\"pdfUrl\":\"https://pdf.example/{number}.pdf\"}}", Encoding.UTF8, "application/json")
        };
    }

    protected override void Dispose(bool disposing)
    {
    }

    public sealed record EArchiveCall(string Uri, string? Body);
}
