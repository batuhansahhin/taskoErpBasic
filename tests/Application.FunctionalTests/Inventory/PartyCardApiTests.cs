using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Inventory.StockEntries;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Parties;
using Tasko.Application.Parties.Customers.Commands.CreateCustomer;
using Tasko.Application.Parties.Customers.Commands.RecordCustomerCollection;
using Tasko.Application.Parties.Customers.Commands.RecordCustomerOpeningBalance;
using Tasko.Application.Parties.Customers.Commands.UpdateCustomer;
using Tasko.Application.Parties.Suppliers.Commands.CreateSupplier;
using Tasko.Application.Parties.Suppliers.Queries.GetSupplierDetail;
using Tasko.Domain.Constants;
using Tasko.Domain.Enums;

namespace Tasko.ApiTests;

/// <summary>4.11: cari kart tamamlama (VKN/TCKN, adresler, iletişim, çalışma koşulları, banka, belgeye birincil adres).</summary>
public class PartyCardApiTests
{
    private const string ValidVkn = "1234567890";
    private const string ValidTckn = "10000000146";
    private const string ValidIban = "TR33 0006 2000 0000 0123 4567 80";

    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [TestCase(PartyKind.Company, null, "VKN zorunludur")]
    [TestCase(PartyKind.Company, "1234567891", "kontrol hanesi")]
    [TestCase(PartyKind.Company, ValidTckn, "10 hane")]
    [TestCase(PartyKind.Person, null, "TC kimlik no zorunludur")]
    [TestCase(PartyKind.Person, "10000000147", "kontrol haneleri")]
    [TestCase(PartyKind.Person, ValidVkn, "11 hane")]
    public async Task TaxNumberIsRequiredAndCheckedByPartyKind(PartyKind kind, string? taxNumber, string message)
    {
        using var client = await _factory.LoginAsAsync(Roles.Administrator);
        var response = await client.PostAsJsonAsync("/api/Customers", new CreateCustomerCommand
        {
            PartyKind = kind,
            Title = "Deneme A.Ş.",
            FirstName = "Ayşe",
            LastName = "Yılmaz",
            TaxNumber = taxNumber
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldContain(message);
    }

    [Test]
    public async Task PersonNeedsFirstAndLastName()
    {
        using var client = await _factory.LoginAsAsync(Roles.Administrator);
        var response = await client.PostAsJsonAsync("/api/Customers", new CreateCustomerCommand
        {
            PartyKind = PartyKind.Person,
            FirstName = "Ayşe",
            TaxNumber = ValidTckn
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldContain("soyad zorunludur");
    }

    [Test]
    public async Task OnlyOnePrimaryAddressPerTypeAndIbanIsChecked()
    {
        using var client = await _factory.LoginAsAsync(Roles.Administrator);
        var twoPrimaries = await client.PostAsJsonAsync("/api/Customers", Company() with
        {
            Addresses =
            [
                new PartyAddressDto { AddressType = PartyAddressType.Invoice, IsPrimary = true, City = "İstanbul" },
                new PartyAddressDto { AddressType = PartyAddressType.Invoice, IsPrimary = true, City = "Ankara" }
            ]
        });
        twoPrimaries.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await twoPrimaries.Content.ReadAsStringAsync()).ShouldContain("birincil adres");

        var badIban = await client.PostAsJsonAsync("/api/Customers", Company() with
        {
            BankAccounts = [new PartyBankAccountDto { BankName = "Ziraat", Iban = "TR000006200000000123456780" }]
        });
        badIban.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await badIban.Content.ReadAsStringAsync()).ShouldContain("IBAN");
    }

    [Test]
    public async Task FullSupplierCardRoundTripsAndPrimaryAddressReachesGoodsReceipt()
    {
        using var client = await _factory.LoginAsAsync(Roles.Administrator);
        var created = await client.PostAsJsonAsync("/api/Suppliers", new CreateSupplierCommand
        {
            PartyKind = PartyKind.Company,
            Title = "Kırtasiye Dünyası Ltd.",
            TaxOffice = "Kadıköy",
            TaxNumber = ValidVkn,
            OnlineReconciliation = true,
            IsEInvoiceTaxpayer = true,
            PaymentTermDays = 45,
            DefaultPaymentMethod = PaymentMethod.Transfer,
            DiscountRate = 5m,
            Note = "Pazartesi teslim",
            Addresses =
            [
                new PartyAddressDto { AddressType = PartyAddressType.Delivery, City = "Bursa", FreeText = "Depo" },
                new PartyAddressDto
                {
                    AddressType = PartyAddressType.Invoice,
                    City = "İstanbul",
                    District = "Kadıköy",
                    Neighbourhood = "Caferağa Mah.",
                    Street = "Moda Cad.",
                    BuildingNo = "12",
                    DoorNo = "3",
                    PostalCode = "34710"
                }
            ],
            Contacts = [new PartyContactDto { ContactType = PartyContactType.Email, Value = "satis@kirtasiye.test" }],
            ContactPersons = [new PartyContactPersonDto { FullName = "Mehmet Kaya", Role = "Satış" }],
            BankAccounts = [new PartyBankAccountDto { BankName = "Ziraat", Iban = ValidIban }]
        });
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var id = await created.Content.ReadFromJsonAsync<int>();

        var detail = (await client.GetFromJsonAsync<SupplierDetailDto>($"/api/Suppliers/{id}"))!;
        detail.Name.ShouldBe("Kırtasiye Dünyası Ltd.");
        detail.AccountCategory.ShouldBe("320.01");
        detail.UsedOnInvoice.ShouldBeTrue();
        detail.PaymentTermDays.ShouldBe(45);
        detail.DefaultPaymentMethod.ShouldBe(PaymentMethod.Transfer);
        detail.DiscountRate.ShouldBe(5m);
        detail.Addresses.Count.ShouldBe(2);
        detail.Addresses.ShouldAllBe(address => address.IsPrimary);
        detail.Contacts.ShouldHaveSingleItem().Value.ShouldBe("satis@kirtasiye.test");
        detail.ContactPersons.ShouldHaveSingleItem().FullName.ShouldBe("Mehmet Kaya");
        detail.BankAccounts.ShouldHaveSingleItem().Iban.ShouldBe("TR330006200000000123456780");

        var lookups = (await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups"))!;
        var entry = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = new DateOnly(2026, 12, 9),
            WarehouseId = lookups.Warehouses[0].Id,
            SupplierId = id,
            Lines = [new StockEntryLineInput { StockCardId = lookups.StockCards[0].Id, Quantity = 1, UnitCost = 4 }]
        });
        entry.StatusCode.ShouldBe(HttpStatusCode.Created);
        var entryId = await entry.Content.ReadFromJsonAsync<int>();

        var document = (await client.GetFromJsonAsync<StockEntryDetailDto>($"/api/StockEntries/{entryId}"))!;
        document.PartyAddress.ShouldBe("Caferağa Mah. Moda Cad. No:12 D:3, 34710, Kadıköy / İstanbul");
    }

    [Test]
    public async Task CustomerDocumentPrefersPrimaryDeliveryAddress()
    {
        using var client = await _factory.LoginAsAsync(Roles.Administrator);
        var created = await client.PostAsJsonAsync("/api/Customers", new CreateCustomerCommand
        {
            PartyKind = PartyKind.Person,
            FirstName = "Ayşe",
            LastName = "Yılmaz",
            TaxNumber = ValidTckn,
            Addresses =
            [
                new PartyAddressDto { AddressType = PartyAddressType.Invoice, City = "İstanbul", FreeText = "Fatura adresi" },
                new PartyAddressDto { AddressType = PartyAddressType.Delivery, City = "İzmir", FreeText = "Eski depo" },
                new PartyAddressDto { AddressType = PartyAddressType.Delivery, IsPrimary = true, City = "İzmir", FreeText = "Yeni depo" }
            ]
        });
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var id = await created.Content.ReadFromJsonAsync<int>();

        var lookups = (await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups"))!;
        var entry = await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualOut,
            DocumentDate = new DateOnly(2026, 12, 9),
            WarehouseId = lookups.Warehouses[0].Id,
            CustomerId = id,
            Lines = [new StockEntryLineInput { StockCardId = lookups.StockCards[0].Id, Quantity = 1, UnitCost = 4 }]
        });
        entry.StatusCode.ShouldBe(HttpStatusCode.Created, await entry.Content.ReadAsStringAsync());
        var entryId = await entry.Content.ReadFromJsonAsync<int>();

        var document = (await client.GetFromJsonAsync<StockEntryDetailDto>($"/api/StockEntries/{entryId}"))!;
        document.PartyAddress.ShouldBe("Yeni depo, İzmir");
    }

    [Test]
    public async Task ListsCarryKindCategoryAndEDocumentFlagsForColumnFilters()
    {
        using var client = await _factory.LoginAsAsync(Roles.Administrator);
        (await client.PostAsJsonAsync("/api/Customers", Company() with { IsEInvoiceTaxpayer = true, Contacts = [new PartyContactDto { ContactType = PartyContactType.Mobile, Value = "5550001122" }] }))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        (await client.PostAsJsonAsync("/api/Suppliers", new CreateSupplierCommand
        {
            PartyKind = PartyKind.Person,
            Name = "Ali Veli",
            FirstName = "Ali",
            LastName = "Veli",
            TaxNumber = "10000000146",
            IsEDespatchTaxpayer = true
        })).StatusCode.ShouldBe(HttpStatusCode.Created);

        var customer = (await client.GetFromJsonAsync<List<CustomerListItemDto>>("/api/Customers"))!.Single(row => row.Name == "Deneme A.Ş.");
        customer.PartyKind.ShouldBe(PartyKind.Company);
        customer.AccountCategory.ShouldBe("120.01");
        customer.TaxNumber.ShouldBe(ValidVkn);
        customer.IsEInvoiceTaxpayer.ShouldBeTrue();
        customer.IsEDespatchTaxpayer.ShouldBeFalse();
        customer.Phone.ShouldBe("5550001122");

        var supplier = (await client.GetFromJsonAsync<List<SupplierListItemDto>>("/api/Suppliers"))!.Single(row => row.Name == "Ali Veli");
        supplier.PartyKind.ShouldBe(PartyKind.Person);
        supplier.AccountCategory.ShouldBe("320.01");
        supplier.IsEDespatchTaxpayer.ShouldBeTrue();
        supplier.IsActive.ShouldBeTrue();
    }

    [Test]
    public async Task ExtendedCustomerCardFieldsNotesContractsOpenOrdersAndSummaryReportWork()
    {
        using var client = await _factory.LoginAsAsync(Roles.Administrator);

        var invalidContract = await client.PostAsJsonAsync("/api/Customers", Company() with
        {
            Contracts =
            [
                new PartyContractDto
                {
                    ContractNo = "SZ-BAD",
                    StartDate = new DateOnly(2026, 6, 1),
                    EndDate = new DateOnly(2026, 5, 1),
                    Amount = 1000m
                }
            ]
        });
        invalidContract.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var created = await client.PostAsJsonAsync("/api/Customers", Company() with
        {
            AccountType = "Alıcı + Satıcı",
            Sector = "Hediyelik Eşya",
            VatExempt = true,
            EInvoiceUrnPostCode = "urn:mail:defaultpk@deneme.com.tr",
            MersisNo = "0123456789000019",
            SpendingUnitTaxNumber = "9876543210",
            SalesNote = "Kırılacak ürün özenli paketlensin",
            CreditLimit = 50000m,
            RiskLimitAction = RiskLimitAction.Block,
            IsBlacklisted = true,
            ContactPersons =
            [
                new PartyContactPersonDto
                {
                    FullName = "Zeynep Demir",
                    Department = "Satınalma",
                    Role = "Müdür",
                    Phone = "02124440000",
                    MobilePhone = "05321112233",
                    Email = "zeynep@deneme.test",
                    IsActive = true
                }
            ],
            BankAccounts =
            [
                new PartyBankAccountDto
                {
                    BankName = "Garanti BBVA",
                    BranchName = "Kadıköy Şubesi",
                    Iban = ValidIban,
                    IsActive = true
                }
            ],
            InfoNotes =
            [
                new PartyInfoNoteDto
                {
                    Reason = "Tahsilat Hatırlatma",
                    NoteDate = new DateOnly(2026, 4, 15),
                    StaffName = "Batuhan",
                    Alert = true,
                    IsActive = true,
                    Content = "Ay sonu ödeme teyit edildi"
                }
            ],
            Contracts =
            [
                new PartyContractDto
                {
                    ContractNo = "SZ-2026-01",
                    StartDate = new DateOnly(2026, 1, 1),
                    EndDate = new DateOnly(2026, 12, 31),
                    Amount = 120000m
                }
            ]
        });
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var id = await created.Content.ReadFromJsonAsync<int>();

        var detail = (await client.GetFromJsonAsync<CustomerDetailDto>($"/api/Customers/{id}"))!;
        detail.AccountType.ShouldBe("Alıcı + Satıcı");
        detail.Sector.ShouldBe("Hediyelik Eşya");
        detail.VatExempt.ShouldBeTrue();
        detail.EInvoiceUrnPostCode.ShouldBe("urn:mail:defaultpk@deneme.com.tr");
        detail.MersisNo.ShouldBe("0123456789000019");
        detail.SpendingUnitTaxNumber.ShouldBe("9876543210");
        detail.SalesNote.ShouldBe("Kırılacak ürün özenli paketlensin");
        detail.CreditLimit.ShouldBe(50000m);
        detail.RiskLimitAction.ShouldBe(RiskLimitAction.Block);
        detail.IsBlacklisted.ShouldBeTrue();
        detail.ContactPersons.ShouldHaveSingleItem().Department.ShouldBe("Satınalma");
        detail.ContactPersons[0].MobilePhone.ShouldBe("05321112233");
        detail.BankAccounts.ShouldHaveSingleItem().BranchName.ShouldBe("Kadıköy Şubesi");
        detail.InfoNotes.ShouldHaveSingleItem().Reason.ShouldBe("Tahsilat Hatırlatma");
        detail.InfoNotes[0].Alert.ShouldBeTrue();
        detail.Contracts.ShouldHaveSingleItem().ContractNo.ShouldBe("SZ-2026-01");
        detail.Contracts[0].Amount.ShouldBe(120000m);

        var updated = await client.PutAsJsonAsync($"/api/Customers/{id}", new UpdateCustomerCommand
        {
            CustomerId = id,
            Code = detail.Code,
            PartyKind = PartyKind.Company,
            Title = "Deneme A.Ş.",
            TaxNumber = ValidVkn,
            IsActive = true,
            CreditLimit = 75000m,
            RiskLimitAction = RiskLimitAction.Warn,
            IsBlacklisted = false,
            AccountType = "Alıcı",
            Sector = "Perakende",
            VatExempt = false,
            SalesNote = "Güncel not",
            InfoNotes = detail.InfoNotes,
            Contracts = detail.Contracts
        });
        updated.StatusCode.ShouldBe(HttpStatusCode.NoContent, await updated.Content.ReadAsStringAsync());

        // Add draft stock document (open order) + opening balance + collection to verify OpenOrderTotal & SummaryReport
        var lookups = (await client.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups"))!;
        (await client.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualOut,
            DocumentDate = DateOnly.FromDateTime(DateTime.UtcNow),
            WarehouseId = lookups.Warehouses[0].Id,
            CustomerId = id,
            Lines = [new StockEntryLineInput { StockCardId = lookups.StockCards[0].Id, Quantity = 5, UnitCost = 250m }]
        })).StatusCode.ShouldBe(HttpStatusCode.Created);

        (await client.PostAsJsonAsync($"/api/Customers/{id}/opening-balance", new RecordCustomerOpeningBalanceCommand
        {
            CustomerId = id,
            Amount = 10000m,
            Note = "Açılış"
        })).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await client.PostAsJsonAsync($"/api/Customers/{id}/collections", new RecordCustomerCollectionCommand
        {
            CustomerId = id,
            Amount = 4000m,
            PaymentMethod = PaymentMethod.Cash,
            Note = "Nakit"
        })).StatusCode.ShouldBe(HttpStatusCode.OK);

        var after = (await client.GetFromJsonAsync<CustomerDetailDto>($"/api/Customers/{id}"))!;
        after.CreditLimit.ShouldBe(75000m);
        after.RiskLimitAction.ShouldBe(RiskLimitAction.Warn);
        after.IsBlacklisted.ShouldBeFalse();
        after.OpenOrderTotal.ShouldBe(1250m);
        after.Balance.ShouldBe(6000m);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var report = (await client.GetFromJsonAsync<PartySummaryReportDto>($"/api/Customers/{id}/summary-report?year={today.Year}"))!;
        report.Year.ShouldBe(today.Year);
        report.MonthlyDebtCredit.Count.ShouldBe(12);
        var currentMonth = report.MonthlyDebtCredit.Single(row => row.Month == today.Month);
        currentMonth.DebitTotal.ShouldBe(10000m);
        currentMonth.CreditTotal.ShouldBe(4000m);
        currentMonth.Balance.ShouldBe(6000m);
        currentMonth.Direction.ShouldBe("B");

        var devir = report.MovementStatuses.Single(row => row.Category == "Cari Devir");
        devir.Debit.ShouldBe(10000m);
        devir.Total.ShouldBe(10000m);
        var tahsilat = report.MovementStatuses.Single(row => row.Category == "Tahsilat");
        tahsilat.Credit.ShouldBe(4000m);
        tahsilat.Total.ShouldBe(4000m);
        report.MovementStatuses.ShouldNotContain(row => row.Category.Contains("Çek") || row.Category.Contains("Senet"));
    }

    private static CreateCustomerCommand Company() => new()
    {
        PartyKind = PartyKind.Company,
        Title = "Deneme A.Ş.",
        TaxNumber = ValidVkn
    };
}
