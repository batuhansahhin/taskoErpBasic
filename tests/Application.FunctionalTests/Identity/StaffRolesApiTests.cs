using System.Net;
using System.Net.Http.Json;
using Tasko.Domain.Constants;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Tasko.ApiTests;

public class StaffRolesApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task AdministratorCanListUsersAndAssignStockClerkRole()
    {
        using var client = await LoginAsync();
        var me = await client.GetFromJsonAsync<StaffMeResponse>("/api/Staff/me");
        me!.Email.ShouldBe("administrator@localhost");
        me.Roles.ShouldContain(Roles.Administrator);

        var users = await client.GetFromJsonAsync<List<StaffUserResponse>>("/api/Staff");
        var admin = users!.Single(item => item.Email == "administrator@localhost");
        admin.Roles.ShouldContain(Roles.Administrator);

        var update = await client.PutAsJsonAsync($"/api/Staff/{admin.Id}", new
        {
            firstName = "Sistem",
            lastName = "Yönetici",
            email = admin.Email,
            roles = new[] { Roles.Administrator, Roles.StockClerk },
            isActive = true
        });
        update.StatusCode.ShouldBe(HttpStatusCode.OK, await update.Content.ReadAsStringAsync());

        var refreshed = await client.GetFromJsonAsync<List<StaffUserResponse>>("/api/Staff");
        refreshed!.Single(item => item.Id == admin.Id).Roles.ShouldContain(Roles.StockClerk);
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
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return client;
    }

    private sealed class StaffMeResponse
    {
        public string Email { get; set; } = string.Empty;

        public List<string> Roles { get; set; } = [];
    }

    private sealed class StaffUserResponse
    {
        public string Id { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;

        public List<string> Roles { get; set; } = [];
    }
}
