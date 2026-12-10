using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Tasko.Application.Finance.BankAccounts;
using Tasko.Application.Finance.Banks;
using Tasko.Application.Finance.CashAccounts;
using Tasko.Application.Finance.FinanceDocuments;
using Tasko.Application.Inventory.StockEntries;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Parties;
using Tasko.Application.Parties.Customers.Commands.CreateCustomer;
using Tasko.Application.Parties.Suppliers.Commands.CreateSupplier;
using Tasko.Application.Reports.Queries.GetCustomerExtract;
using Tasko.Application.Reports.Queries.GetInventoryValuation;
using Tasko.Application.Reports.Queries.GetSalesProfit;
using Tasko.Application.Reports.Queries.GetSupplierExtract;
using Tasko.Application.Sales.StoreSales;
using Tasko.Domain.Constants;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Finance;
using Tasko.Infrastructure.Data;

namespace Tasko.ApiTests;

/// <summary>Sprint 5: mağaza satış fişi — stok, cari, kasa ve banka tek transaction'da; gözlükçü kabul senaryosu.</summary>
public class StoreSaleApiTests
{
    private static readonly DateOnly Today = new(2026, 12, 10);
    private const string FrameBarcode = "8690000000011";

    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task CompletedCashAndCardSaleDropsStockAndClosesRetailCustomerThroughCollections()
    {
        using var admin = await _factory.LoginAsAsync(Roles.Administrator);
        var setup = await ArrangeAsync(admin, openingQuantity: 5);
        using var clerk = await _factory.LoginAsAsync(Roles.StockClerk);

        var saved = await CompleteAsync(clerk, Sale(setup,
            [Line(setup.FrameId, 2), Line(setup.ExamId, 1)],
            [Cash(setup, 1000m), Card(setup, 1700m)]));

        saved.DocumentNo.ShouldBe("SF-000001");
        saved.Posted.ShouldBeTrue();
        (await StockAsync(setup.FrameId)).ShouldBe(3m);
        (await StockLedgerCountAsync(setup.ExamId)).ShouldBe(0);
        (await CashBalanceAsync(admin, setup.CashId)).ShouldBe(1000m);
        (await BankBalanceAsync(admin, setup.BankId)).ShouldBe(1700m);

        var detail = await clerk.GetFromJsonAsync<StoreSaleDetailDto>($"/api/StoreSales/{saved.Id}");
        detail!.IsRetailCustomer.ShouldBeTrue();
        detail.CustomerId.ShouldBeNull();
        detail.Total.ShouldBe(2700m);
        detail.VatTotal.ShouldBe(450m);
        detail.Lines.Single(line => line.IsService).LineTotal.ShouldBe(300m);
        detail.CollectionDocumentNos.ShouldBe(["TH-000001", "GH-000001"]);

        var retail = (await admin.GetFromJsonAsync<List<CustomerListItemDto>>("/api/Customers"))!.Single(c => c.Name == "Perakende Müşteri");
        retail.Balance.ShouldBe(0m);
        (await admin.DeleteAsync($"/api/Customers/{retail.Id}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task CreditPartStaysOnTheSelectedCustomer()
    {
        using var admin = await _factory.LoginAsAsync(Roles.Administrator);
        var setup = await ArrangeAsync(admin, openingQuantity: 5);
        var customerId = await CreateCustomerAsync(admin);

        await CompleteAsync(admin, Sale(setup, [Line(setup.FrameId, 1), Line(setup.ExamId, 1)], [Cash(setup, 500m), Credit(1000m)]) with
        {
            CustomerId = customerId
        });

        (await CustomerBalanceAsync(admin, customerId)).ShouldBe(1000m);
        (await CashBalanceAsync(admin, setup.CashId)).ShouldBe(500m);
        var list = await admin.GetFromJsonAsync<List<StoreSaleListItemDto>>("/api/StoreSales");
        list.ShouldNotBeNull();
        list.Single().CreditAmount.ShouldBe(1000m);
        list.Single().CustomerName.ShouldBe("Ayşe Yılmaz");
    }

    [Test]
    public async Task InvalidSalesAreRejectedAndNothingIsWritten()
    {
        using var admin = await _factory.LoginAsAsync(Roles.Administrator);
        var setup = await ArrangeAsync(admin, openingQuantity: 5);

        var retailCredit = await admin.PostAsJsonAsync("/api/StoreSales", Sale(setup, [Line(setup.FrameId, 1)], [Credit(1200m)]) with { Complete = true });
        retailCredit.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await retailCredit.Content.ReadAsStringAsync()).ShouldContain("Veresiye satışta müşteri seçilmeli.");

        var shortPaid = await admin.PostAsJsonAsync("/api/StoreSales", Sale(setup, [Line(setup.FrameId, 1)], [Cash(setup, 1000m)]) with { Complete = true });
        shortPaid.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await shortPaid.Content.ReadAsStringAsync()).ShouldContain("Ödemeler toplamı");

        var tooMany = await admin.PostAsJsonAsync("/api/StoreSales", Sale(setup, [Line(setup.FrameId, 6)], [Cash(setup, 7200m)]) with { Complete = true });
        tooMany.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await tooMany.Content.ReadAsStringAsync()).ShouldContain("Satılabilir stok yetersiz");

        (await admin.GetFromJsonAsync<List<StoreSaleListItemDto>>("/api/StoreSales"))!.ShouldBeEmpty();
        (await admin.GetFromJsonAsync<List<FinanceDocumentListItemDto>>("/api/FinanceDocuments"))!.ShouldBeEmpty();
        (await StockAsync(setup.FrameId)).ShouldBe(5m);
        (await CashBalanceAsync(admin, setup.CashId)).ShouldBe(0m);

        var generic = await admin.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.StoreSale,
            DocumentDate = Today,
            WarehouseId = setup.WarehouseId,
            Lines = [new StockEntryLineInput { StockCardId = setup.FrameId, Quantity = 1m }]
        });
        generic.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await generic.Content.ReadAsStringAsync()).ShouldContain("Mağaza Satışı ekranından");
    }

    [Test]
    public async Task DraftCanBeEditedPostedOrDeletedButPostedSaleIsLocked()
    {
        using var admin = await _factory.LoginAsAsync(Roles.Administrator);
        var setup = await ArrangeAsync(admin, openingQuantity: 5);

        var draftResponse = await admin.PostAsJsonAsync("/api/StoreSales", Sale(setup, [Line(setup.FrameId, 1)], []));
        draftResponse.StatusCode.ShouldBe(HttpStatusCode.Created, await draftResponse.Content.ReadAsStringAsync());
        var draft = (await draftResponse.Content.ReadFromJsonAsync<StoreSaleSavedDto>())!;
        draft.Posted.ShouldBeFalse();
        (await StockAsync(setup.FrameId)).ShouldBe(5m);

        var updated = await admin.PutAsJsonAsync($"/api/StoreSales/{draft.Id}", Sale(setup, [Line(setup.FrameId, 2, price: 1000m)], [Cash(setup, 2000m)]));
        updated.StatusCode.ShouldBe(HttpStatusCode.OK, await updated.Content.ReadAsStringAsync());
        (await admin.PostAsync($"/api/StoreSales/{draft.Id}/post", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await StockAsync(setup.FrameId)).ShouldBe(3m);
        (await CashBalanceAsync(admin, setup.CashId)).ShouldBe(2000m);

        (await admin.PostAsync($"/api/StoreSales/{draft.Id}/post", null)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await admin.DeleteAsync($"/api/StoreSales/{draft.Id}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await admin.PutAsJsonAsync($"/api/StoreSales/{draft.Id}", Sale(setup, [Line(setup.FrameId, 1)], []))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var second = (await (await admin.PostAsJsonAsync("/api/StoreSales", Sale(setup, [Line(setup.ExamId, 1)], []))).Content.ReadFromJsonAsync<StoreSaleSavedDto>())!;
        (await admin.DeleteAsync($"/api/StoreSales/{second.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task BarcodeFindsTheCardWithStorePriceAndAvailableStock()
    {
        using var admin = await _factory.LoginAsAsync(Roles.Administrator);
        var setup = await ArrangeAsync(admin, openingQuantity: 5);

        var exact = await admin.GetFromJsonAsync<List<StoreSaleItemDto>>($"/api/StoreSales/items?term={FrameBarcode}&warehouseId={setup.WarehouseId}");
        var item = exact!.ShouldHaveSingleItem();
        item.ExactMatch.ShouldBeTrue();
        item.StockCardId.ShouldBe(setup.FrameId);
        item.UnitPrice.ShouldBe(1200m);
        item.VatRate.ShouldBe(20m);
        item.Available.ShouldBe(5m);

        var service = await admin.GetFromJsonAsync<List<StoreSaleItemDto>>($"/api/StoreSales/items?term=muayene&warehouseId={setup.WarehouseId}");
        var exam = service!.ShouldHaveSingleItem();
        exam.IsService.ShouldBeTrue();
        exam.Available.ShouldBeNull();
        exam.ExactMatch.ShouldBeFalse();

        var form = await admin.GetFromJsonAsync<StoreSaleFormDto>("/api/StoreSales/form");
        form!.CashAccounts.ShouldContain(option => option.Id == setup.CashId);
        form.Customers.ShouldNotContain(option => option.Name == "Perakende Müşteri");
    }

    [Test]
    public async Task StoreSalesRequireStoreSalesRole()
    {
        using var client = await _factory.LoginAsAsync(Roles.B2CManager);
        (await client.GetAsync("/api/StoreSales")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await client.GetAsync("/api/StoreSales/form")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await client.PostAsJsonAsync("/api/StoreSales", new SaveStoreSaleCommand())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await client.PostAsync("/api/StoreSales/1/post", null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    /// <summary>
    /// 5.3 Gözlükçü: şirket kartını kasa olarak açar, tedarikçiden çerçeve alır, bedeli şirket kartıyla öder,
    /// kart borcunu bankadan virmanla kapatır, mağazada ürün ve muayene satar (nakit + kart, bir de veresiye).
    /// </summary>
    [Test]
    public async Task OpticianAcceptanceScenarioEndsWithExpectedBalances()
    {
        using var admin = await _factory.LoginAsAsync(Roles.Administrator);
        var setup = await ArrangeAsync(admin, openingQuantity: 0);
        var companyCard = await CreateCashAsync(admin, "Yapı Kredi Şirket Kartı", CashAccountType.CompanyCreditCard);
        var supplier = await admin.PostAsJsonAsync("/api/Suppliers", new CreateSupplierCommand { Name = "Cam Optik Tedarik", TaxNumber = "1234567890" });
        supplier.StatusCode.ShouldBe(HttpStatusCode.Created, await supplier.Content.ReadAsStringAsync());
        var supplierId = await supplier.Content.ReadFromJsonAsync<int>();
        var customerId = await CreateCustomerAsync(admin);

        await FinanceAsync(admin, FinanceDocumentType.Opening, Fin(FinanceAccountKind.Bank, setup.BankId, FinanceSide.Debit, 20000m));
        await ManualEntryAsync(admin, setup, supplierId, quantity: 10, unitCost: 500m);
        (await SupplierBalanceAsync(admin, supplierId)).ShouldBe(5000m);

        await FinanceAsync(admin, FinanceDocumentType.Payment,
            Fin(FinanceAccountKind.Cash, companyCard, FinanceSide.Credit, 5000m, isHeader: true),
            Fin(FinanceAccountKind.Supplier, supplierId, FinanceSide.Debit, 5000m));
        (await CashBalanceAsync(admin, companyCard)).ShouldBe(-5000m);

        await FinanceAsync(admin, FinanceDocumentType.Virement,
            Fin(FinanceAccountKind.Bank, setup.BankId, FinanceSide.Credit, 5000m),
            Fin(FinanceAccountKind.Cash, companyCard, FinanceSide.Debit, 5000m));

        await CompleteAsync(admin, Sale(setup, [Line(setup.FrameId, 2), Line(setup.ExamId, 1)], [Cash(setup, 1000m), Card(setup, 1700m)]));
        await CompleteAsync(admin, Sale(setup, [Line(setup.FrameId, 1)], [Credit(1200m)]) with { CustomerId = customerId });

        (await StockAsync(setup.FrameId)).ShouldBe(7m);
        (await CashBalanceAsync(admin, setup.CashId)).ShouldBe(1000m);
        (await BankBalanceAsync(admin, setup.BankId)).ShouldBe(16700m);
        (await CashBalanceAsync(admin, companyCard)).ShouldBe(0m);
        (await SupplierBalanceAsync(admin, supplierId)).ShouldBe(0m);
        (await CustomerBalanceAsync(admin, customerId)).ShouldBe(1200m);
    }

    [Test]
    public async Task ExtractsTitleLinesByDocumentAndEndOnTheCardBalance()
    {
        using var admin = await _factory.LoginAsAsync(Roles.Administrator);
        var setup = await ArrangeAsync(admin, openingQuantity: 0);
        var supplier = await admin.PostAsJsonAsync("/api/Suppliers", new CreateSupplierCommand { Name = "Cam Optik Tedarik", TaxNumber = "1234567890" });
        var supplierId = await supplier.Content.ReadFromJsonAsync<int>();
        var customerId = await CreateCustomerAsync(admin);
        await ManualEntryAsync(admin, setup, supplierId, quantity: 4, unitCost: 500m);
        await FinanceAsync(admin, FinanceDocumentType.Payment,
            Fin(FinanceAccountKind.Cash, setup.CashId, FinanceSide.Credit, 1500m, isHeader: true),
            Fin(FinanceAccountKind.Supplier, supplierId, FinanceSide.Debit, 1500m));
        await CompleteAsync(admin, Sale(setup, [Line(setup.FrameId, 1), Line(setup.ExamId, 1)], [Cash(setup, 500m), Credit(1000m)]) with
        {
            CustomerId = customerId
        });

        var customer = await admin.GetFromJsonAsync<CustomerExtractDto>($"/api/Reports/customer-extract?customerId={customerId}");
        customer!.Lines.Select(line => (line.DocumentNo, line.EntryTitle, line.Debit, line.Credit, line.Balance)).ShouldBe(
        [
            ("SF-000001", "Mağaza satışı", 1500m, 0m, 1500m),
            ("TH-000001", "Tahsilat Makbuzu", 0m, 500m, 1000m)
        ]);
        customer.ClosingBalance.ShouldBe(await CustomerBalanceAsync(admin, customerId));

        var supplierExtract = await admin.GetFromJsonAsync<SupplierExtractDto>($"/api/Reports/supplier-extract?supplierId={supplierId}");
        supplierExtract!.Lines.Select(line => line.EntryTitle).ShouldBe(["Alım borcu", "Tediye Makbuzu"]);
        supplierExtract.ClosingBalance.ShouldBe(500m);
        supplierExtract.ClosingBalance.ShouldBe(await SupplierBalanceAsync(admin, supplierId));
    }

    [Test]
    public async Task SalesProfitCountsStoreSalesAsStoreChannelAndInventoryMatchesMovements()
    {
        using var admin = await _factory.LoginAsAsync(Roles.Administrator);
        var setup = await ArrangeAsync(admin, openingQuantity: 5);
        await CompleteAsync(admin, Sale(setup, [Line(setup.FrameId, 2), Line(setup.ExamId, 1)], [Cash(setup, 2700m)]));

        var store = await admin.GetFromJsonAsync<SalesProfitDto>("/api/Reports/sales-profit?channel=Store");
        store!.NetSales.ShouldBe(2700m);
        store.CostOfGoods.ShouldBe(1000m);
        store.MarketplaceDeduction.ShouldBe(0m);
        // Çerçeve: 1200 − 500 − (200 − 83,33 KDV) = 583,33; muayene: 300 − 50 KDV = 250.
        store.NetProfit.ShouldBe(2 * 583.3333m + 250m, 0.01m);
        store.Items.Single(row => row.StockCardId == setup.ExamId).CostOfGoods.ShouldBe(0m);

        var all = await admin.GetFromJsonAsync<SalesProfitDto>("/api/Reports/sales-profit?channel=All");
        all!.NetSales.ShouldBe(2700m);
        var marketplace = await admin.GetFromJsonAsync<SalesProfitDto>("/api/Reports/sales-profit?channel=Marketplace");
        marketplace!.Items.ShouldBeEmpty();

        var inventory = await admin.GetFromJsonAsync<InventoryValuationDto>("/api/Reports/inventory");
        var frame = inventory!.Items.Single(row => row.StockCardId == setup.FrameId);
        frame.OnHand.ShouldBe(3m);
        frame.OnHand.ShouldBe(await LedgerQuantityAsync(setup.FrameId));
        frame.InventoryValue.ShouldBe(1500m);
        inventory.Items.ShouldNotContain(row => row.StockCardId == setup.ExamId && row.OnHand != 0);
    }

    /// <summary>
    /// Sprint 8.2: mağaza satışı ve manuel giriş stoğu değiştirince pazaryerine eşlenmiş kartın yeni miktarı kuyruğa
    /// düşer ve eşleme "kuyrukta" olur; eşlenmemiş kart (muayene hizmeti hariç tutulur) kuyruğa girmez.
    /// </summary>
    [Test]
    public async Task StoreSaleAndManualEntryQueueMappedStockForMarketplaces()
    {
        using var admin = await _factory.LoginAsAsync(Roles.Administrator);
        var setup = await ArrangeAsync(admin, openingQuantity: 5);
        int otherCardId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.MarketplaceStockSyncs.Count().ShouldBe(0);
            var frame = db.StockCards.Single(card => card.Id == setup.FrameId);
            var other = new StockCard
            {
                CompanyId = frame.CompanyId, CategoryId = frame.CategoryId, Code = "GZL-0002", Name = "Eşlenmemiş Çerçeve",
                CardType = StockCardType.Commercial, UnitCode = "ADET", CanPurchase = true, CanSell = true,
                PurchaseVatRate = 20m, SalesVatRate = 20m, PurchasePrice = 400m, StorePrice = 900m
            };
            db.StockCards.Add(other);
            db.MarketplaceProductMappings.Add(new MarketplaceProductMapping
            {
                CompanyId = frame.CompanyId,
                StockCardId = frame.Id,
                Channel = SalesChannel.Trendyol,
                ExternalBarcode = "TY-FRAME-1",
                SyncStatus = MarketplaceSyncStatus.Synced
            });
            await db.SaveChangesAsync();
            otherCardId = other.Id;
        }

        await CompleteAsync(admin, Sale(setup, [Line(setup.FrameId, 2)], [Cash(setup, 2400m)]));
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.MarketplaceStockSyncs.Single().ShouldSatisfyAllConditions(
                sync => sync.StockCardId.ShouldBe(setup.FrameId),
                sync => sync.Quantity.ShouldBe(3m),
                sync => sync.Status.ShouldBe(MarketplaceStockSync.Queued));
            db.MarketplaceProductMappings.Single().SyncStatus.ShouldBe(MarketplaceSyncStatus.Queued);
        }

        await ManualEntryAsync(admin, setup, supplierId: null, quantity: 4, unitCost: 500m);
        var otherEntry = await admin.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = DateOnly.FromDateTime(DateTime.UtcNow),
            WarehouseId = setup.WarehouseId,
            Lines = [new StockEntryLineInput { StockCardId = otherCardId, Quantity = 3m, UnitCost = 400m }]
        });
        otherEntry.StatusCode.ShouldBe(HttpStatusCode.Created, await otherEntry.Content.ReadAsStringAsync());
        (await admin.PostAsync($"/api/StockEntries/{await otherEntry.Content.ReadFromJsonAsync<int>()}/post", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var queued = db.MarketplaceStockSyncs.OrderBy(sync => sync.Id).ToList();
            queued.Select(sync => sync.StockCardId).ShouldAllBe(id => id == setup.FrameId);
            queued.Select(sync => sync.Quantity).ShouldBe([3m, 7m]);
        }
    }

    private async Task<decimal> LedgerQuantityAsync(int cardId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return db.StockLedgerEntries.Where(e => e.StockCardId == cardId).AsEnumerable().Sum(e => e.Quantity);
    }

    private sealed record Setup(int WarehouseId, int FrameId, int ExamId, int CashId, int BankId);

    private async Task<Setup> ArrangeAsync(HttpClient admin, decimal openingQuantity)
    {
        int warehouseId, frameId, examId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var companyId = db.Companies.Single().Id;
            warehouseId = db.Warehouses.Where(w => w.CompanyId == companyId).OrderBy(w => w.Id).First().Id;
            var category = new StockCategory
            {
                CompanyId = companyId, Code = "GZL", Name = "Gözlük", CardType = StockCardType.Commercial, UnitCode = "ADET",
                CanPurchase = true, CanSell = true, PurchaseVatRate = 20m, SalesVatRate = 20m
            };
            db.StockCategories.Add(category);
            await db.SaveChangesAsync();
            var frame = new StockCard
            {
                CompanyId = companyId, CategoryId = category.Id, Code = "GZL-0001", Name = "Çerçeve Model A", Barcode = FrameBarcode,
                CardType = StockCardType.Commercial, UnitCode = "ADET", CanPurchase = true, CanSell = true,
                PurchaseVatRate = 20m, SalesVatRate = 20m, PurchasePrice = 500m, StorePrice = 1200m
            };
            var exam = new StockCard
            {
                CompanyId = companyId, CategoryId = category.Id, Code = "HZM-0001", Name = "Göz Muayenesi",
                CardType = StockCardType.Service, UnitCode = "ADET", CanSell = true, SalesVatRate = 20m, StorePrice = 300m
            };
            db.StockCards.AddRange(frame, exam);
            await db.SaveChangesAsync();
            frameId = frame.Id;
            examId = exam.Id;
        }

        var cashId = await CreateCashAsync(admin, "Merkez Kasa", CashAccountType.Cash);
        var bank = await admin.PostAsJsonAsync("/api/Banks", new SaveBankCommand { Name = "Garanti", SwiftCode = "TGBATRIS" });
        bank.StatusCode.ShouldBe(HttpStatusCode.Created);
        var account = await admin.PostAsJsonAsync("/api/BankAccounts", new SaveBankAccountCommand
        {
            Name = "Garanti Vadesiz",
            BankId = (await bank.Content.ReadFromJsonAsync<BankDto>())!.Id,
            Iban = "TR330006100519786457841326",
            AccountType = BankAccountType.Checking
        });
        account.StatusCode.ShouldBe(HttpStatusCode.Created, await account.Content.ReadAsStringAsync());
        var setup = new Setup(warehouseId, frameId, examId, cashId, (await account.Content.ReadFromJsonAsync<BankAccountDto>())!.Id);

        if (openingQuantity > 0)
        {
            await ManualEntryAsync(admin, setup, supplierId: null, openingQuantity, unitCost: 500m);
        }

        return setup;
    }

    private static async Task ManualEntryAsync(HttpClient client, Setup setup, int? supplierId, decimal quantity, decimal unitCost)
    {
        var created = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = Today,
            WarehouseId = setup.WarehouseId,
            SupplierId = supplierId,
            Lines = [new StockEntryLineInput { StockCardId = setup.FrameId, Quantity = quantity, UnitCost = unitCost }]
        });
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var id = await created.Content.ReadFromJsonAsync<int>();
        var posted = await client.PostAsync($"/api/StockEntries/{id}/post", null);
        posted.IsSuccessStatusCode.ShouldBeTrue(await posted.Content.ReadAsStringAsync());
    }

    private static async Task<int> CreateCashAsync(HttpClient client, string name, CashAccountType type)
    {
        var response = await client.PostAsJsonAsync("/api/CashAccounts", new SaveCashAccountCommand { Name = name, AccountType = type });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<CashAccountDto>())!.Id;
    }

    private static async Task<int> CreateCustomerAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/Customers", new CreateCustomerCommand
        {
            Name = "Ayşe Yılmaz",
            TaxNumber = "1234567890",
            Contacts = [new PartyContactDto { ContactType = PartyContactType.Mobile, Value = "5551112233" }]
        });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<int>();
    }

    private static FinanceDocumentLineInput Fin(FinanceAccountKind kind, int id, FinanceSide side, decimal amount, bool isHeader = false) =>
        new() { AccountKind = kind, AccountId = id, Side = side, Amount = amount, IsHeader = isHeader };

    private static async Task FinanceAsync(HttpClient client, FinanceDocumentType type, params FinanceDocumentLineInput[] lines)
    {
        var created = await client.PostAsJsonAsync("/api/FinanceDocuments", new SaveFinanceDocumentCommand { DocumentType = type, DocumentDate = Today, Lines = lines });
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var id = await created.Content.ReadFromJsonAsync<int>();
        var posted = await client.PostAsync($"/api/FinanceDocuments/{id}/post", null);
        posted.StatusCode.ShouldBe(HttpStatusCode.NoContent, await posted.Content.ReadAsStringAsync());
    }

    private static SaveStoreSaleCommand Sale(Setup setup, List<StoreSaleLineInput> lines, List<StoreSalePaymentInput> payments) => new()
    {
        DocumentDate = Today, WarehouseId = setup.WarehouseId, Lines = lines, Payments = payments
    };

    private static StoreSaleLineInput Line(int cardId, decimal quantity, decimal? price = null) =>
        new() { StockCardId = cardId, Quantity = quantity, UnitPrice = price };

    private static StoreSalePaymentInput Cash(Setup setup, decimal amount) => new() { Method = PaymentMethod.Cash, Amount = amount, CashAccountId = setup.CashId };

    private static StoreSalePaymentInput Card(Setup setup, decimal amount) => new() { Method = PaymentMethod.Card, Amount = amount, BankAccountId = setup.BankId };

    private static StoreSalePaymentInput Credit(decimal amount) => new() { Method = PaymentMethod.Credit, Amount = amount };

    private static async Task<StoreSaleSavedDto> CompleteAsync(HttpClient client, SaveStoreSaleCommand command)
    {
        var response = await client.PostAsJsonAsync("/api/StoreSales", command with { Complete = true });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<StoreSaleSavedDto>())!;
    }

    private async Task<decimal> StockAsync(int cardId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return db.StockBalances.Where(b => b.StockCardId == cardId).AsEnumerable().Sum(b => b.Quantity);
    }

    private async Task<int> StockLedgerCountAsync(int cardId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return db.StockLedgerEntries.Count(e => e.StockCardId == cardId);
    }

    private static async Task<decimal> CashBalanceAsync(HttpClient client, int id) =>
        (await client.GetFromJsonAsync<List<CashAccountDto>>("/api/CashAccounts"))!.Single(c => c.Id == id).Balance;

    private static async Task<decimal> BankBalanceAsync(HttpClient client, int id) =>
        (await client.GetFromJsonAsync<List<BankAccountDto>>("/api/BankAccounts"))!.Single(b => b.Id == id).Balance;

    private static async Task<decimal> CustomerBalanceAsync(HttpClient client, int id) =>
        (await client.GetFromJsonAsync<List<CustomerListItemDto>>("/api/Customers"))!.Single(c => c.Id == id).Balance;

    private static async Task<decimal> SupplierBalanceAsync(HttpClient client, int id) =>
        (await client.GetFromJsonAsync<List<SupplierListItemDto>>("/api/Suppliers"))!.Single(s => s.Id == id).Balance;
}
