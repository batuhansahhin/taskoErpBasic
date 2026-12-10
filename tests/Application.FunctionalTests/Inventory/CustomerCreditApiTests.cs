using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Parties;
using Tasko.Application.Parties.Customers.Commands.CreateCustomer;
using Tasko.Application.Parties.Customers.Commands.RecordCustomerCollection;
using Tasko.Application.Parties.Customers.Commands.RecordCustomerOpeningBalance;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

public class CustomerCreditApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task OpeningBalanceWritesLedgerAndCollectionReducesDebt()
    {
        using var client = await LoginAsync();

        var created = await client.PostAsJsonAsync("/api/Customers", new CreateCustomerCommand
        {
            Name = "Ayşe Yılmaz",
            TaxNumber = "1234567890",
            Contacts = [new PartyContactDto { ContactType = PartyContactType.Mobile, Value = "5551112233" }],
            CreditLimit = 100m
        });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var customerId = await created.Content.ReadFromJsonAsync<int>();

        var firstOpening = await client.PostAsJsonAsync($"/api/Customers/{customerId}/opening-balance", new RecordCustomerOpeningBalanceCommand
        {
            Amount = 80m,
            Note = "Devir borç"
        });
        firstOpening.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await firstOpening.Content.ReadFromJsonAsync<CustomerBalanceDto>())!.Balance.ShouldBe(80m);

        var collection = await client.PostAsJsonAsync($"/api/Customers/{customerId}/collections", new RecordCustomerCollectionCommand
        {
            Amount = 30m,
            PaymentMethod = PaymentMethod.Cash,
            CashAccountId = await FinanceTestData.CashAccountIdAsync(client),
            Note = "Elden"
        });
        collection.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await collection.Content.ReadFromJsonAsync<CustomerBalanceDto>())!.Balance.ShouldBe(50m);

        var tooMuch = await client.PostAsJsonAsync($"/api/Customers/{customerId}/collections", new RecordCustomerCollectionCommand
        {
            Amount = 80m,
            PaymentMethod = PaymentMethod.Card,
            CashAccountId = await FinanceTestData.CashAccountIdAsync(client)
        });
        tooMuch.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var opening = await client.PostAsJsonAsync($"/api/Customers/{customerId}/opening-balance", new RecordCustomerOpeningBalanceCommand
        {
            Amount = 20m,
            Note = "Eski defter"
        });
        opening.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await opening.Content.ReadFromJsonAsync<CustomerBalanceDto>())!.Balance.ShouldBe(70m);

        var detail = await client.GetFromJsonAsync<CustomerDetailDto>($"/api/Customers/{customerId}");
        detail!.Contacts.ShouldHaveSingleItem().Value.ShouldBe("5551112233");
        detail.Balance.ShouldBe(70m);
        detail.Entries.Count.ShouldBe(3);
        detail.Entries.ShouldContain(entry => entry.EntryType == CustomerLedgerEntryType.OpeningBalance && entry.Amount == 80m && entry.DocumentNo == "CD-000001");
        detail.Entries.ShouldContain(entry => entry.EntryType == CustomerLedgerEntryType.Collection && entry.Amount == -30m && entry.PaymentMethod == PaymentMethod.Cash && entry.DocumentNo == "TH-000001");
        detail.Entries.ShouldContain(entry => entry.EntryType == CustomerLedgerEntryType.OpeningBalance && entry.Amount == 20m && entry.DocumentNo == "CD-000002");
        detail.CodeLocked.ShouldBeTrue();
        (await client.DeleteAsync($"/api/Customers/{customerId}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.PutAsJsonAsync($"/api/Customers/{customerId}", new Tasko.Application.Parties.Customers.Commands.UpdateCustomer.UpdateCustomerCommand
        {
            Code = "0000000099",
            Name = "Ayşe Yılmaz",
            TaxNumber = "1234567890",
            Contacts = [new PartyContactDto { ContactType = PartyContactType.Mobile, Value = "5551112233" }],
            CreditLimit = 100m,
            IsActive = false
        })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.PutAsJsonAsync($"/api/Customers/{customerId}", new Tasko.Application.Parties.Customers.Commands.UpdateCustomer.UpdateCustomerCommand
        {
            Code = detail.Code,
            Name = "Ayşe Yılmaz",
            TaxNumber = "1234567890",
            Contacts = [new PartyContactDto { ContactType = PartyContactType.Mobile, Value = "5551112233" }],
            CreditLimit = 100m,
            IsActive = false
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Customers.Single(card => card.Id == customerId).CreditLimit.ShouldBe(100m);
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
