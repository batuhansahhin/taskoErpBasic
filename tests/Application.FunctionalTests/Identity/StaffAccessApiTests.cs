using System.Net;
using System.Net.Http.Json;
using Tasko.Domain.Constants;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Tasko.ApiTests;

/// <summary>Sprint 7.10–7.11: kapalı panel kaydı, Yönetici'nin personel eklemesi ve ilk girişte parola değişimi.</summary>
public class StaffAccessApiTests
{
    private const string AdminPassword = "Administrator1!";
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task PanelRegistrationIsClosed()
    {
        using var anon = _factory.CreateClient();
        var register = await anon.PostAsJsonAsync("/api/Users/register", new { email = "yeni@local", password = "Yeni-Parola-1" });
        register.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var login = await anon.PostAsJsonAsync("/api/Users/login?useCookies=true", new { email = "yeni@local", password = "Yeni-Parola-1" });
        login.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task AdministratorAddsStaffWhoMustChangeTheTemporaryPassword()
    {
        using var admin = await LoginAsync(_factory, "administrator@localhost", AdminPassword);
        var created = await admin.PostAsJsonAsync("/api/Staff", new { email = "depo@local", temporaryPassword = "Gecici-1234", roles = new[] { Roles.StockClerk } });
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());

        var duplicate = await admin.PostAsJsonAsync("/api/Staff", new { email = "depo@local", temporaryPassword = "Gecici-1234", roles = new[] { Roles.StockClerk } });
        duplicate.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var noRole = await admin.PostAsJsonAsync("/api/Staff", new { email = "rolsuz@local", temporaryPassword = "Gecici-1234", roles = Array.Empty<string>() });
        noRole.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        using var staff = await LoginAsync(_factory, "depo@local", "Gecici-1234");
        (await staff.GetFromJsonAsync<MeResponse>("/api/Staff/me"))!.MustChangePassword.ShouldBeTrue();
        (await staff.GetAsync("/api/StockCards")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var wrong = await staff.PostAsJsonAsync("/api/Staff/me/password", new { currentPassword = "yanlis", newPassword = "Kalici-5678" });
        wrong.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await wrong.Content.ReadAsStringAsync()).ShouldContain("Mevcut parola hatalı.");

        var changed = await staff.PostAsJsonAsync("/api/Staff/me/password", new { currentPassword = "Gecici-1234", newPassword = "Kalici-5678" });
        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent, await changed.Content.ReadAsStringAsync());
        (await staff.GetFromJsonAsync<MeResponse>("/api/Staff/me"))!.MustChangePassword.ShouldBeFalse();
        (await staff.GetAsync("/api/StockCards")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task AdministratorResetsAForgottenPassword()
    {
        using var admin = await LoginAsync(_factory, "administrator@localhost", AdminPassword);
        var created = await admin.PostAsJsonAsync("/api/Staff", new { email = "kasa@local", temporaryPassword = "Gecici-1234", roles = new[] { Roles.Finance } });
        var staffId = (await created.Content.ReadFromJsonAsync<StaffResponse>())!.Id;
        using (var staff = await LoginAsync(_factory, "kasa@local", "Gecici-1234"))
        {
            (await staff.PostAsJsonAsync("/api/Staff/me/password", new { currentPassword = "Gecici-1234", newPassword = "Unutulan-5678" }))
                .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        var reset = await admin.PostAsJsonAsync($"/api/Staff/{staffId}/password", new { temporaryPassword = "Sifirlama-9012" });
        reset.StatusCode.ShouldBe(HttpStatusCode.NoContent, await reset.Content.ReadAsStringAsync());

        using var anon = _factory.CreateClient();
        (await anon.PostAsJsonAsync("/api/Users/login?useCookies=true", new { email = "kasa@local", password = "Unutulan-5678" }))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        using var again = await LoginAsync(_factory, "kasa@local", "Sifirlama-9012");
        (await again.GetFromJsonAsync<MeResponse>("/api/Staff/me"))!.MustChangePassword.ShouldBeTrue();
        (await again.GetAsync("/api/Customers")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var adminId = (await admin.GetFromJsonAsync<List<StaffResponse>>("/api/Staff"))!.Single(item => item.Email == "administrator@localhost").Id;
        (await admin.PostAsJsonAsync($"/api/Staff/{adminId}/password", new { temporaryPassword = "Kendi-1234" }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task OnlyAdministratorResetsPasswords()
    {
        using var finance = await _factory.LoginAsAsync(Roles.Finance);
        var reset = await finance.PostAsJsonAsync("/api/Staff/herhangi/password", new { temporaryPassword = "Gecici-1234" });
        reset.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task OnlyAdministratorAddsStaff()
    {
        using var finance = await _factory.LoginAsAsync(Roles.Finance);
        var created = await finance.PostAsJsonAsync("/api/Staff", new { email = "kasa@local", temporaryPassword = "Gecici-1234", roles = new[] { Roles.Finance } });
        created.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task DevelopmentAdministratorCanComeFromSettings()
    {
        await using var configured = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Seed:AdminEmail", "yonetici@firma.test");
            builder.UseSetting("Seed:AdminPassword", "Ayardan-Gelen-1");
        });
        using var admin = await LoginAsync(configured, "yonetici@firma.test", "Ayardan-Gelen-1");

        (await admin.GetFromJsonAsync<MeResponse>("/api/Staff/me"))!.MustChangePassword.ShouldBeFalse();
        var staff = (await admin.GetFromJsonAsync<List<StaffResponse>>("/api/Staff"))!;
        staff.ShouldContain(item => item.Email == "yonetici@firma.test");
        staff.ShouldNotContain(item => item.Email == "administrator@localhost");
    }

    [Test]
    public async Task DefaultAdministratorMustChangeThePasswordFirst()
    {
        await using var seeded = _factory.WithWebHostBuilder(builder => builder.UseSetting("Seed:RequireAdminPasswordChange", "true"));
        using var admin = await LoginAsync(seeded, "administrator@localhost", AdminPassword);

        (await admin.GetFromJsonAsync<MeResponse>("/api/Staff/me"))!.MustChangePassword.ShouldBeTrue();
        (await admin.GetAsync("/api/Staff")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var changed = await admin.PostAsJsonAsync("/api/Staff/me/password", new { currentPassword = AdminPassword, newPassword = "Yonetici-Yeni-1" });
        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent, await changed.Content.ReadAsStringAsync());
        (await admin.GetAsync("/api/Staff")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static async Task<HttpClient> LoginAsync(WebApplicationFactory<Program> factory, string email, string password)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, AllowAutoRedirect = false });
        var login = await client.PostAsJsonAsync("/api/Users/login?useCookies=true", new { email, password });
        login.StatusCode.ShouldBe(HttpStatusCode.OK, await login.Content.ReadAsStringAsync());
        return client;
    }

    private sealed class StaffResponse
    {
        public string Id { get; init; } = string.Empty;

        public string Email { get; init; } = string.Empty;
    }

    private sealed class MeResponse
    {
        public bool MustChangePassword { get; init; }
    }
}
