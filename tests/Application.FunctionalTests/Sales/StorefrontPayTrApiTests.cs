using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Tasko.Application.Sales.Storefront.Commands.CompleteCardPayment;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

/// <summary>PayTR gerçek modu: token isteği sahte PayTR'ye gider, sipariş yalnız imzalı bildirimle onaylanır.</summary>
public partial class StorefrontApiTests
{
    private const string MerchantId = "123456";
    private const string MerchantKey = "test-merchant-key";
    private const string MerchantSalt = "test-merchant-salt";

    [Test]
    public async Task LiveCardCheckoutSignsTheTokenRequestAndOnlyTheSignedNotificationPostsTheSale()
    {
        var paytr = new FakePayTr();
        await using var live = LiveFactory(paytr);
        using var anon = live.CreateClient();
        var (orderId, token) = await PendingCardOrderAsync(anon, live: true);

        var form = paytr.Requests.ShouldHaveSingleItem();
        form["merchant_id"].ShouldBe(MerchantId);
        form["merchant_oid"].ShouldBe(token);
        form["payment_amount"].ShouldBe("8000");
        form["currency"].ShouldBe("TL");
        form["test_mode"].ShouldBe("1");
        form["user_ip"].ShouldBe("127.0.0.1");
        form["email"].ShouldBe("magaza@ornek.com");
        form["merchant_ok_url"].ShouldBe($"https://magaza.test/odeme/kart-sonuc?token={token}");
        form["merchant_fail_url"].ShouldBe($"https://magaza.test/odeme/kart-sonuc?token={token}&status=failed");
        var basket = Encoding.UTF8.GetString(Convert.FromBase64String(form["user_basket"]));
        basket.ShouldContain("\"80.00\",1]");
        var hashStr = MerchantId + "127.0.0.1" + token + "magaza@ornek.com" + "8000" + form["user_basket"] + "0" + "0" + "TL" + "1";
        form["paytr_token"].ShouldBe(Sign(hashStr + MerchantSalt));

        var forged = await Notify(anon, token, "success", "8000", hash: "sahte");
        forged.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        PaymentStatusOf(orderId).ShouldBe(PaymentStatus.Pending);

        var browser = await anon.PostAsJsonAsync("/api/storefront/payments/complete", new CompleteCardPaymentCommand { Token = token, Status = "success" });
        browser.StatusCode.ShouldBe(HttpStatusCode.OK);
        PaymentStatusOf(orderId).ShouldBe(PaymentStatus.Pending);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var notified = await Notify(anon, token, "success", "8000");
            notified.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await notified.Content.ReadAsStringAsync()).ShouldBe("OK");
            notified.Content.Headers.ContentType!.MediaType.ShouldBe("text/plain");
        }

        PaymentStatusOf(orderId).ShouldBe(PaymentStatus.Paid);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.FinanceDocuments.AsNoTracking().Count().ShouldBe(1);
        RetailEntries(db).Count(item => item.EntryType == CustomerLedgerEntryType.CreditSale).ShouldBe(1);
    }

    [Test]
    public async Task FailedNotificationCancelsTheOrderAndAMismatchedAmountIsNotAccepted()
    {
        var paytr = new FakePayTr();
        await using var live = LiveFactory(paytr);
        using var anon = live.CreateClient();
        var (orderId, token) = await PendingCardOrderAsync(anon, live: true);

        var mismatched = await Notify(anon, token, "success", "7000");
        mismatched.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        PaymentStatusOf(orderId).ShouldBe(PaymentStatus.Pending);

        var failed = await Notify(anon, token, "failed", "8000");
        failed.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await failed.Content.ReadAsStringAsync()).ShouldBe("OK");

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var order = db.MarketplaceOrders.AsNoTracking().Single(item => item.Id == orderId);
        order.PaymentStatus.ShouldBe(PaymentStatus.Failed);
        order.Status.ShouldBe(MarketplaceOrderStatus.Cancelled);
        var cardId = db.MarketplaceOrders.Where(item => item.Id == orderId).SelectMany(item => item.Lines).Select(line => line.StockCardId).Single();
        db.StockBalances.AsNoTracking().Single(item => item.StockCardId == cardId).Quantity.ShouldBe(2m);
        db.FinanceDocuments.AsNoTracking().ShouldBeEmpty();
    }

    [Test]
    public async Task RejectedTokenRequestLeavesNoOrderBehind()
    {
        var paytr = new FakePayTr { Reject = "Zorunlu alan degeri gecersiz: merchant_id" };
        await using var live = LiveFactory(paytr);
        using var anon = live.CreateClient();
        using var client = await LoginAsync();
        var (cardId, _) = await PricedProductAsync(client, "red-vitrin", 2m);
        await ShowUncategorized(client, collectionBank: await CollectionBankAsync(client));
        await SetContactEmailAsync();

        var sale = await anon.PostAsJsonAsync("/api/storefront/checkout", Checkout("red-vitrin", "5557778899", "Kredi Kartı", 1m));
        sale.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await sale.Content.ReadAsStringAsync();
        problem.ShouldContain("Kart ödemesi başlatılamadı", customMessage: problem);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.MarketplaceOrders.AsNoTracking().ShouldBeEmpty();
        db.StockBalances.AsNoTracking().Single(item => item.StockCardId == cardId).Quantity.ShouldBe(2m);
    }

    private static Task<HttpResponseMessage> Notify(HttpClient anon, string token, string status, string amount, string? hash = null)
    {
        var fields = new Dictionary<string, string>
        {
            ["merchant_oid"] = token,
            ["status"] = status,
            ["total_amount"] = amount,
            ["payment_amount"] = amount,
            ["payment_type"] = "card",
            ["currency"] = "TL",
            ["test_mode"] = "1",
            ["hash"] = hash ?? Sign(token + MerchantSalt + status + amount)
        };
        if (status == "failed")
        {
            fields["failed_reason_code"] = "6";
            fields["failed_reason_msg"] = "Müşteri ödeme sayfasından ayrıldı";
        }

        return anon.PostAsync("/api/storefront/payments/paytr-notification", new FormUrlEncodedContent(fields));
    }

    private static string Sign(string message)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(MerchantKey));
        return Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(message)));
    }

    private WebApplicationFactory<Program> LiveFactory(FakePayTr paytr) => _factory.WithWebHostBuilder(builder =>
    {
        builder.UseSetting("PayTR:MerchantId", MerchantId);
        builder.UseSetting("PayTR:MerchantKey", MerchantKey);
        builder.UseSetting("PayTR:MerchantSalt", MerchantSalt);
        builder.UseSetting("PayTR:StorefrontBaseUrl", "https://magaza.test/");
        builder.ConfigureTestServices(services =>
        {
            services.ConfigureHttpClientDefaults(http => http.ConfigurePrimaryHttpMessageHandler(() => paytr));
            services.AddSingleton<IStartupFilter, LoopbackClientIp>();
        });
    });

    private async Task SetContactEmailAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        foreach (var company in db.Companies)
        {
            company.ContactEmail = "magaza@ornek.com";
        }

        await db.SaveChangesAsync();
    }

    /// <summary>Test sunucusunda bağlantı IP'si boştur; gerçek istek gibi 127.0.0.1 verilir.</summary>
    private sealed class LoopbackClientIp : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                context.Connection.RemoteIpAddress ??= IPAddress.Loopback;
                return nextMiddleware(context);
            });
            next(app);
        };
    }

    /// <summary>PayTR token ucu yerine geçer; gelen formu saklar.</summary>
    private sealed class FakePayTr : HttpMessageHandler
    {
        public List<Dictionary<string, string>> Requests { get; } = [];

        public string? Reject { get; init; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            request.RequestUri!.ToString().ShouldBe("https://www.paytr.com/odeme/api/get-token");
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            Requests.Add(body.Split('&').Select(pair => pair.Split('=', 2))
                .ToDictionary(pair => WebUtility.UrlDecode(pair[0]), pair => WebUtility.UrlDecode(pair[1])));
            var json = Reject is null
                ? """{"status":"success","token":"iframe-token"}"""
                : $$"""{"status":"failed","reason":"{{Reject}}"}""";
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }

        // Fabrika işleyiciyi bırakınca da tekrar kullanılabilsin.
        protected override void Dispose(bool disposing)
        {
        }
    }
}
