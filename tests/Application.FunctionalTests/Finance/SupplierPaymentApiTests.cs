using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Parties;
using Tasko.Application.Parties.Suppliers.Commands.CreateSupplier;
using Tasko.Application.Parties.Suppliers.Commands.RecordSupplierOpeningBalance;
using Tasko.Application.Parties.Suppliers.Commands.RecordSupplierPayment;
using Tasko.Application.Reports.Queries.GetSupplierExtract;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

public class SupplierPaymentApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task OpeningAndPaymentReduceSupplierBalanceAndGoodsReceiptCreatesPayable()
    {
        using var client = await LoginAsync();
        var created = await client.PostAsJsonAsync("/api/Suppliers", new CreateSupplierCommand { Name = "Sprint4 Tedarikçi", TaxNumber = "1234567890" });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var supplierId = await created.Content.ReadFromJsonAsync<int>();

        var opening = await client.PostAsJsonAsync($"/api/Suppliers/{supplierId}/opening-balance", new RecordSupplierOpeningBalanceCommand
        {
            Amount = 100m,
            Note = "Devir"
        });
        opening.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await opening.Content.ReadFromJsonAsync<SupplierBalanceDto>())!.Balance.ShouldBe(100m);

        var payment = await client.PostAsJsonAsync($"/api/Suppliers/{supplierId}/payments", new RecordSupplierPaymentCommand
        {
            Amount = 40m,
            PaymentMethod = PaymentMethod.Cash,
            CashAccountId = await FinanceTestData.CashAccountIdAsync(client)
        });
        payment.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await payment.Content.ReadFromJsonAsync<SupplierBalanceDto>())!.Balance.ShouldBe(60m);

        var lookups = await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var warehouseId = lookups!.Warehouses[0].Id;
        var stockCardId = lookups.StockCards[0].Id;
        var receipt = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = new DateOnly(2026, 11, 16),
            WarehouseId = warehouseId,
            SupplierId = supplierId,
            Lines =
            [
                new Tasko.Application.Inventory.StockEntries.StockEntryLineInput
                {
                    StockCardId = stockCardId,
                    Quantity = 2m,
                    UnitCost = 10m
                }
            ]
        });
        receipt.StatusCode.ShouldBe(HttpStatusCode.Created);
        var receiptId = await receipt.Content.ReadFromJsonAsync<int>();
        (await client.PostAsync($"/api/StockEntries/{receiptId}/post", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using (var scope = _factory.Services.CreateScope())
        {
            var balance = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().SupplierLedgerEntries
                .Where(entry => entry.SupplierId == supplierId)
                .Sum(entry => entry.Amount);
            balance.ShouldBe(80m);
        }

        var extract = await client.GetFromJsonAsync<SupplierExtractDto>($"/api/Reports/supplier-extract?supplierId={supplierId}");
        extract!.ClosingBalance.ShouldBe(80m);
        extract.Lines.Count.ShouldBeGreaterThan(0);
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
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new Exception($"Login failed: {(int)response.StatusCode} {body}");
        }

        return client;
    }
}
