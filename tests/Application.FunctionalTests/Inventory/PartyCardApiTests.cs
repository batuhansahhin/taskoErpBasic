using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Inventory.StockEntries;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Parties;
using Tasko.Application.Parties.Customers.Commands.CreateCustomer;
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

    private static CreateCustomerCommand Company() => new()
    {
        PartyKind = PartyKind.Company,
        Title = "Deneme A.Ş.",
        TaxNumber = ValidVkn
    };
}
