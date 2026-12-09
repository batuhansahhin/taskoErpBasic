using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Tasko.Application.Parties.Customers.Commands.CreateCustomer;
using Tasko.Application.Sales.B2B.Commands.LoginB2B;
using Tasko.Application.Sales.Storefront.Commands.RegisterStorefrontCustomer;
using Tasko.Application.Sales.Storefront.Commands.SaveStorefrontCustomerAddress;
using Tasko.Domain.Constants;
using Tasko.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

/// <summary>
/// Sprint 1.5: portal kimliği token'dan <c>IPortalUser</c> ile çözülür ve <c>[PortalAuthorize]</c>
/// davranışında DB durumuyla birlikte doğrulanır; request'ler müşteri id'si taşımaz.
/// </summary>
public class PortalIdentityApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task DealerTokenStopsWorkingWhenDealerIsDeactivatedOrDemoted()
    {
        using var dealer = await LoginDealerAsync("BAYI-PI1");
        (await dealer.GetAsync("/api/b2b/account")).StatusCode.ShouldBe(HttpStatusCode.OK);

        await UpdateDealerAsync("BAYI-PI1", customer => customer.IsActive = false);
        (await dealer.GetAsync("/api/b2b/account")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await dealer.GetAsync("/api/b2b/catalog")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        await UpdateDealerAsync("BAYI-PI1", customer =>
        {
            customer.IsActive = true;
            customer.IsB2BDealer = false;
        });
        (await dealer.GetAsync("/api/b2b/account")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task MissingOrForgedTokensAreRejected()
    {
        using var anonymous = _factory.CreateClient();
        (await anonymous.GetAsync("/api/b2b/catalog")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.GetAsync("/api/storefront/account/profile")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        anonymous.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-real-token");
        (await anonymous.GetAsync("/api/b2b/account")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.GetAsync("/api/storefront/account/orders")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task TokensDoNotCrossPortals()
    {
        var (customer, customerToken) = await RegisterCustomerAsync("capraz@example.com");
        using (customer)
        {
            using var asDealer = _factory.CreateClient();
            asDealer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", customerToken);
            (await asDealer.GetAsync("/api/b2b/account")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        using var dealer = await LoginDealerAsync("BAYI-PI2");
        (await dealer.GetAsync("/api/storefront/account/profile")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task CustomerCannotReachAnotherCustomersAddress()
    {
        var (owner, _) = await RegisterCustomerAsync("sahip@example.com");
        var (other, _) = await RegisterCustomerAsync("diger@example.com");
        using (owner)
        using (other)
        {
            var created = await owner.PostAsJsonAsync("/api/storefront/account/addresses", new SaveStorefrontCustomerAddressCommand
            {
                Title = "Ev",
                RecipientName = "Adres Sahibi",
                City = "İstanbul",
                FullAddress = "Test Mah. 1"
            });
            created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
            var address = await created.Content.ReadFromJsonAsync<StorefrontCustomerAddressDto>();

            // Müşteri id'si artık istekte taşınmaz; diğer müşterinin token'ı yalnızca kendi adreslerini görür.
            (await other.DeleteAsync($"/api/storefront/account/addresses/{address!.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await other.PutAsJsonAsync($"/api/storefront/account/addresses/{address.Id}", new SaveStorefrontCustomerAddressCommand
            {
                Title = "Ele Geçir",
                RecipientName = "Saldırgan",
                City = "Ankara",
                FullAddress = "X"
            })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await other.GetFromJsonAsync<List<StorefrontCustomerAddressDto>>("/api/storefront/account/addresses"))!.ShouldBeEmpty();

            var ownerAddresses = await owner.GetFromJsonAsync<List<StorefrontCustomerAddressDto>>("/api/storefront/account/addresses");
            ownerAddresses!.Single().Title.ShouldBe("Ev");
        }
    }

    private async Task<HttpClient> LoginDealerAsync(string code)
    {
        using var admin = await _factory.LoginAsAsync(Roles.Administrator);
        var created = await admin.PostAsJsonAsync("/api/Customers", new CreateCustomerCommand
        {
            Name = "Portal Bayi " + code,
            TaxNumber = "1234567890",
            IsB2BDealer = true,
            DealerLoginCode = code,
            DealerPassword = "Bayi1234"
        });
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());

        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/b2b/login", new LoginB2BCommand { DealerLoginCode = code, Password = "Bayi1234" });
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var session = await login.Content.ReadFromJsonAsync<B2BLoginDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session!.SessionKey);
        return client;
    }

    private async Task UpdateDealerAsync(string code, Action<Tasko.Domain.Entities.Customer> change)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var customer = await db.Customers.SingleAsync(item => item.DealerLoginCode == code);
        change(customer);
        await db.SaveChangesAsync();
    }

    private async Task<(HttpClient Client, string Token)> RegisterCustomerAsync(string email)
    {
        var client = _factory.CreateClient();
        var registered = await client.PostAsJsonAsync("/api/storefront/auth/register", new RegisterStorefrontCustomerCommand
        {
            FullName = "Portal Üye",
            Email = email,
            Phone = "5550001122",
            Password = "Sifre123!"
        });
        registered.StatusCode.ShouldBe(HttpStatusCode.OK, await registered.Content.ReadAsStringAsync());
        var auth = await registered.Content.ReadFromJsonAsync<StorefrontAuthDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return (client, auth.AccessToken);
    }
}
