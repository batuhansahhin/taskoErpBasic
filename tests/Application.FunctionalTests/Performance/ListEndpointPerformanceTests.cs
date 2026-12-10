using System.Diagnostics;
using System.Net;
using Tasko.Application.Inventory;
using Tasko.Domain.Constants;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Finance;
using Tasko.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

/// <summary>
/// Sprint 10.1: canlı hacme yakın veriyle ana liste uçlarının süresini ölçer.
/// Tohumlama uzun sürdüğü için açıkça çalıştırılır:
/// <c>dotnet test tests/Application.FunctionalTests --filter "TestCategory=Performance"</c>.
/// </summary>
[Explicit("Hacimli ölçüm; Sprint 10.1 performans raporu için açıkça çalıştırılır.")]
[Category("Performance")]
public class ListEndpointPerformanceTests
{
    /// <summary>Uygulamanın "yavaş istek" eşiği (<c>PerformanceBehaviour</c>) ile aynı.</summary>
    private const int TargetMilliseconds = 500;

    private const int StockCards = 2000;
    private const int Customers = 1000;
    private const int Suppliers = 200;
    private const int Receipts = 1500;
    private const int Sales = 2000;
    private const int Collections = 2000;

    private SqliteApiFactory _factory = null!;

    [OneTimeSetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [OneTimeTearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task MainListEndpointsAnswerWithinTargetOnLaunchVolume()
    {
        using var client = await _factory.LoginAsAsync(Roles.Administrator);
        var seeded = await SeedAsync();

        string[] endpoints =
        [
            "/api/StockCards",
            "/api/Customers",
            "/api/Suppliers",
            "/api/StockEntries?documentType=ManualEntry",
            "/api/StoreSales",
            "/api/FinanceDocuments",
            "/api/FinanceDocuments?documentType=Collection",
            "/api/StockLedger?page=1&pageSize=50",
            "/api/PartyTransactions",
            "/api/Reports/inventory",
            "/api/Reports/sales-profit",
            "/api/Reports/customer-balances",
            "/api/Reports/supplier-balances",
            $"/api/Reports/customer-extract?customerId={seeded.CustomerId}",
            $"/api/Reports/stock-extract?stockCardId={seeded.StockCardId}",
            "/api/CashAccounts",
            "/api/e-archive-invoices?invoiced=false",
            "/api/Dashboard",
            "/api/SaleReturns/sales"
        ];

        var results = new List<(string Endpoint, long Milliseconds, HttpStatusCode Status)>();
        foreach (var endpoint in endpoints)
        {
            // İlk çağrı derleme ve önbelleği ısıtır; üç ölçümün ortancası alınır.
            (await client.GetAsync(endpoint)).Dispose();
            var timings = new List<long>();
            var status = HttpStatusCode.OK;
            for (var attempt = 0; attempt < 3; attempt++)
            {
                var watch = Stopwatch.StartNew();
                using var response = await client.GetAsync(endpoint);
                await response.Content.ReadAsByteArrayAsync();
                watch.Stop();
                status = response.StatusCode;
                timings.Add(watch.ElapsedMilliseconds);
            }

            timings.Sort();
            results.Add((endpoint, timings[1], status));
        }

        TestContext.Out.WriteLine($"Hacim: {StockCards} stok kartı, {Customers} müşteri, {Suppliers} tedarikçi, {Receipts} giriş fişi, {Sales} mağaza satışı, {Collections} tahsilat.");
        TestContext.Out.WriteLine("| Uç | Süre (ms) | Durum |");
        TestContext.Out.WriteLine("|---|---:|---|");
        foreach (var result in results)
        {
            TestContext.Out.WriteLine($"| `{result.Endpoint}` | {result.Milliseconds} | {(int)result.Status} |");
        }

        results.Where(result => result.Status != HttpStatusCode.OK).Select(result => result.Endpoint).ShouldBeEmpty();
        results.Where(result => result.Milliseconds > TargetMilliseconds)
            .Select(result => $"{result.Endpoint}: {result.Milliseconds} ms")
            .ShouldBeEmpty();
    }

    private async Task<(int CustomerId, int StockCardId)> SeedAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var posting = scope.ServiceProvider.GetRequiredService<IStockPostingService>();
        context.ChangeTracker.AutoDetectChangesEnabled = false;

        var company = await context.Companies.OrderBy(item => item.Id).FirstAsync();
        var categoryId = await context.StockCategories.Where(item => item.CompanyId == company.Id).OrderBy(item => item.Id).Select(item => item.Id).FirstAsync();
        var warehouseId = await context.Warehouses.Where(item => item.CompanyId == company.Id).OrderBy(item => item.Id).Select(item => item.Id).FirstAsync();

        var cards = Enumerable.Range(1, StockCards).Select(index => new StockCard
        {
            CompanyId = company.Id,
            CategoryId = categoryId,
            Code = $"PRF-{index:00000}",
            Name = $"Performans ürünü {index}",
            Barcode = $"869{index:0000000000}",
            CardType = StockCardType.Commercial,
            UnitCode = "ADET",
            CanPurchase = true,
            CanSell = true,
            SalesVatRate = 20m,
            PurchaseVatRate = 20m,
            PurchasePrice = 40m + index % 50,
            StorePrice = 100m + index % 50
        }).ToList();
        context.StockCards.AddRange(cards);

        var customers = Enumerable.Range(1, Customers)
            .Select(index => new Customer { CompanyId = company.Id, Code = $"PRF-M{index:00000}", Name = $"Performans müşterisi {index}" })
            .ToList();
        context.Customers.AddRange(customers);
        context.Suppliers.AddRange(Enumerable.Range(1, Suppliers)
            .Select(index => new Supplier { CompanyId = company.Id, Code = $"PRF-T{index:00000}", Name = $"Performans tedarikçisi {index}" }));

        var cash = new CashAccount { CompanyId = company.Id, Code = "PRF-KASA", Name = "Performans kasası", AccountType = CashAccountType.Cash };
        context.CashAccounts.Add(cash);
        await SaveAsync(context);

        var date = new DateOnly(2026, 1, 1);
        for (var index = 0; index < Receipts; index++)
        {
            var document = StockDocument.CreateDraft(company.Id, StockDocumentType.ManualEntry, $"PRF-MG{index:000000}", date.AddDays(index % 300), warehouseId, null);
            for (var line = 0; line < 3; line++)
            {
                document.AddLine(cards[(index * 3 + line) % cards.Count].Id, 20m, 40m);
            }

            context.StockDocuments.Add(document);
            await SaveAsync(context);
            await posting.PostAsync(document, CancellationToken.None);
            await SaveAsync(context);
        }

        for (var index = 0; index < Sales; index++)
        {
            var customer = customers[index % customers.Count];
            var document = StockDocument.CreateDraft(company.Id, StockDocumentType.StoreSale, $"PRF-SF{index:000000}", date.AddDays(index % 300), warehouseId, null);
            document.CustomerId = customer.Id;
            document.AddLine(cards[index % cards.Count].Id, 1m, 40m, 120m, vatRate: 20m);
            document.AddLine(cards[(index + 7) % cards.Count].Id, 2m, 40m, 100m, vatRate: 20m);
            document.AddSalePayment(PaymentMethod.Credit, 320m);
            context.StockDocuments.Add(document);
            await SaveAsync(context);
            await posting.PostAsync(document, CancellationToken.None);
            context.CustomerLedgerEntries.Add(new CustomerLedgerEntry
            {
                CompanyId = company.Id,
                CustomerId = customer.Id,
                EntryType = CustomerLedgerEntryType.CreditSale,
                TransactionDate = document.DocumentDate,
                Amount = 320m,
                StockDocument = document,
                DocumentNo = document.DocumentNo
            });
            await SaveAsync(context);
        }

        await SaveAsync(context);

        for (var index = 0; index < Collections; index++)
        {
            var customer = customers[index % customers.Count];
            var document = FinanceDocument.CreateDraft(company.Id, FinanceDocumentType.Collection, $"PRF-TM{index:000000}", date.AddDays(index % 300), null);
            document.AddLine(FinanceAccountKind.Cash, cash.Id, FinanceSide.Debit, 100m, isHeader: true);
            document.AddLine(FinanceAccountKind.Customer, customer.Id, FinanceSide.Credit, 100m);
            document.Post(DateTimeOffset.UtcNow);
            context.FinanceDocuments.Add(document);
            context.CustomerLedgerEntries.Add(new CustomerLedgerEntry
            {
                CompanyId = company.Id,
                CustomerId = customer.Id,
                EntryType = CustomerLedgerEntryType.FinanceDocument,
                TransactionDate = document.DocumentDate,
                Amount = -100m,
                FinanceDocument = document,
                DocumentNo = document.DocumentNo
            });
            if (index % 500 == 499)
            {
                await SaveAsync(context);
            }
        }

        await SaveAsync(context);
        return (customers[0].Id, cards[0].Id);
    }

    private static async Task SaveAsync(ApplicationDbContext context)
    {
        context.ChangeTracker.DetectChanges();
        await context.SaveChangesAsync();
    }
}
