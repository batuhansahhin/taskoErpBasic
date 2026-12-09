using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Tasko.Application.Sales.Storefront.Commands.RegisterStorefrontCustomer;
using Tasko.Application.Sales.Storefront.Commands.SaveStorefrontCustomerAddress;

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
    public async Task MissingOrForgedTokensAreRejected()
    {
        using var anonymous = _factory.CreateClient();
        (await anonymous.GetAsync("/api/storefront/account/profile")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        anonymous.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-real-token");
        (await anonymous.GetAsync("/api/storefront/account/orders")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task StorefrontTokenDoesNotOpenPanel()
    {
        var (customer, customerToken) = await RegisterCustomerAsync("capraz@example.com");
        customer.Dispose();

        using var asPanel = _factory.CreateClient();
        asPanel.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", customerToken);
        (await asPanel.GetAsync("/api/Customers")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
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
