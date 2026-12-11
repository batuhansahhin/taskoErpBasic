using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Staff;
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
    public async Task AdministratorAddsStaffWithAOneTimeFirstLoginCode()
    {
        using var admin = await LoginAsync(_factory, "administrator@localhost", AdminPassword);
        var created = await Create(admin, "depo@local", Roles.StockClerk);
        created.TemporaryPassword.ShouldMatch("^[A-HJ-NP-Za-km-z2-9]{4}-[A-HJ-NP-Za-km-z2-9]{4}$");
        var member = created.Member;
        (member.FirstName, member.LastName, member.Phone, member.Title, member.BloodType).ShouldBe(("Ayşe", "Depo", "05321234567", "Depo Sorumlusu", "0 Rh (+)"));
        member.IsActive.ShouldBeTrue();
        member.ProfileId.ShouldNotBeNull();

        var list = (await admin.GetFromJsonAsync<List<StaffMemberDto>>("/api/Staff"))!;
        list.Single(item => item.Email == "depo@local").Roles.ShouldBe([Roles.StockClerk]);
        list.Single(item => item.Email == "administrator@localhost").IsSelf.ShouldBeTrue();

        var duplicate = await admin.PostAsJsonAsync("/api/Staff", Input("depo@local", Roles.StockClerk));
        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await duplicate.Content.ReadAsStringAsync()).ShouldContain("Bu e-posta ile kayıtlı personel var.");
        (await admin.PostAsJsonAsync("/api/Staff", Input("rolsuz@local"))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await admin.PostAsJsonAsync("/api/Staff", Input("adsiz@local", Roles.Finance) with { FirstName = "" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        using var staff = await LoginAsync(_factory, "depo@local", created.TemporaryPassword);
        (await staff.GetFromJsonAsync<MeResponse>("/api/Staff/me"))!.MustChangePassword.ShouldBeTrue();
        (await staff.GetAsync("/api/StockCards")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var wrong = await staff.PostAsJsonAsync("/api/Staff/me/password", new { currentPassword = "yanlis", newPassword = "Kalici-5678" });
        (await wrong.Content.ReadAsStringAsync()).ShouldContain("Mevcut parola hatalı.");
        var changed = await staff.PostAsJsonAsync("/api/Staff/me/password", new { currentPassword = created.TemporaryPassword, newPassword = "Kalici-5678" });
        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent, await changed.Content.ReadAsStringAsync());
        (await staff.GetAsync("/api/StockCards")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task AdministratorEditsProfileEmailAndRoles()
    {
        using var admin = await LoginAsync(_factory, "administrator@localhost", AdminPassword);
        var created = await Create(admin, "kasa@local", Roles.Finance);
        await Create(admin, "dolu@local", Roles.Finance);

        var response = await admin.PutAsJsonAsync($"/api/Staff/{created.Member.Id}", new
        {
            firstName = "Mehmet",
            lastName = "Kasa",
            email = "kasiyer@local",
            phone = "0(555) 111 22 33",
            roles = new[] { Roles.Finance, Roles.StockClerk },
            isActive = true
        });
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var member = (await response.Content.ReadFromJsonAsync<StaffMemberDto>())!;
        (member.Email, member.FirstName, member.Phone).ShouldBe(("kasiyer@local", "Mehmet", "05551112233"));
        member.Roles.ShouldBe([Roles.Finance, Roles.StockClerk]);

        using (var staff = await LoginAsync(_factory, "kasiyer@local", created.TemporaryPassword))
        {
            (await staff.GetFromJsonAsync<MeResponse>("/api/Staff/me"))!.Roles.ShouldBe([Roles.Finance, Roles.StockClerk]);
        }

        var taken = await admin.PutAsJsonAsync($"/api/Staff/{created.Member.Id}", new { firstName = "Mehmet", lastName = "Kasa", email = "dolu@local", roles = new[] { Roles.Finance }, isActive = true });
        taken.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var badDates = await admin.PutAsJsonAsync($"/api/Staff/{created.Member.Id}", new { firstName = "Mehmet", lastName = "Kasa", email = "kasiyer@local", roles = new[] { Roles.Finance }, isActive = true, startDate = "2026-05-01", endDate = "2026-04-01" });
        badDates.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task AdministratorSetsAPasswordThatMustBeChanged()
    {
        using var admin = await LoginAsync(_factory, "administrator@localhost", AdminPassword);
        var created = await Create(admin, "kasa@local", Roles.Finance);
        var staffId = created.Member.Id;

        (await admin.PostAsJsonAsync($"/api/Staff/{staffId}/password", new { password = "Kisa-1" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var reset = await admin.PostAsJsonAsync($"/api/Staff/{staffId}/password", new { password = "Sifirlama-9012" });
        reset.StatusCode.ShouldBe(HttpStatusCode.NoContent, await reset.Content.ReadAsStringAsync());

        using var anon = _factory.CreateClient();
        (await anon.PostAsJsonAsync("/api/Users/login?useCookies=true", new { email = "kasa@local", password = created.TemporaryPassword }))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        using var again = await LoginAsync(_factory, "kasa@local", "Sifirlama-9012");
        (await again.GetFromJsonAsync<MeResponse>("/api/Staff/me"))!.MustChangePassword.ShouldBeTrue();

        var adminId = (await admin.GetFromJsonAsync<List<StaffMemberDto>>("/api/Staff"))!.Single(item => item.IsSelf).Id;
        (await admin.PostAsJsonAsync($"/api/Staff/{adminId}/password", new { password = "Kendi-12345" }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task InactiveAndDeletedStaffCannotSignIn()
    {
        using var admin = await LoginAsync(_factory, "administrator@localhost", AdminPassword);
        var created = await Create(admin, "pasif@local", Roles.StockClerk);
        var id = created.Member.Id;
        (await admin.PutAsJsonAsync($"/api/Staff/{id}", Body("pasif@local", false))).StatusCode.ShouldBe(HttpStatusCode.OK);

        using var anon = _factory.CreateClient();
        (await anon.PostAsJsonAsync("/api/Users/login?useCookies=true", new { email = "pasif@local", password = created.TemporaryPassword }))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await admin.GetFromJsonAsync<List<StaffMemberDto>>("/api/Staff"))!.Single(item => item.Id == id).IsActive.ShouldBeFalse();

        (await admin.PutAsJsonAsync($"/api/Staff/{id}", Body("pasif@local", true))).StatusCode.ShouldBe(HttpStatusCode.OK);
        using (await LoginAsync(_factory, "pasif@local", created.TemporaryPassword))
        {
        }

        (await admin.DeleteAsync($"/api/Staff/{id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await anon.PostAsJsonAsync("/api/Users/login?useCookies=true", new { email = "pasif@local", password = created.TemporaryPassword }))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await admin.GetFromJsonAsync<List<StaffMemberDto>>("/api/Staff"))!.ShouldNotContain(item => item.Id == id);
        (await admin.DeleteAsync($"/api/Staff/{id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task TheLastActiveAdministratorAndOwnAccountAreProtected()
    {
        using var admin = await LoginAsync(_factory, "administrator@localhost", AdminPassword);
        var self = (await admin.GetFromJsonAsync<List<StaffMemberDto>>("/api/Staff"))!.Single(item => item.IsSelf);

        var demote = await admin.PutAsJsonAsync($"/api/Staff/{self.Id}", new { firstName = "Sistem", lastName = "Yönetici", email = self.Email, roles = new[] { Roles.Finance }, isActive = true });
        demote.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await demote.Content.ReadAsStringAsync()).ShouldContain("Son aktif Yönetici");
        (await admin.PutAsJsonAsync($"/api/Staff/{self.Id}", new { firstName = "Sistem", lastName = "Yönetici", email = self.Email, roles = new[] { Roles.Administrator }, isActive = false }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await admin.DeleteAsync($"/api/Staff/{self.Id}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var second = await Create(admin, "ikinci@local", Roles.Administrator);
        (await admin.PutAsJsonAsync($"/api/Staff/{self.Id}", new { firstName = "Sistem", lastName = "Yönetici", email = self.Email, roles = new[] { Roles.Administrator, Roles.Finance }, isActive = true }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        (await admin.DeleteAsync($"/api/Staff/{second.Member.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task OnlyAdministratorManagesStaff()
    {
        foreach (var role in new[] { Roles.Finance, Roles.StockClerk, Roles.B2CManager })
        {
            using var client = await _factory.LoginAsAsync(role);
            (await client.GetAsync("/api/Staff")).StatusCode.ShouldBe(HttpStatusCode.Forbidden, role);
            (await client.PostAsJsonAsync("/api/Staff", Input("kasa@local", Roles.Finance))).StatusCode.ShouldBe(HttpStatusCode.Forbidden, role);
            (await client.PutAsJsonAsync("/api/Staff/herhangi", Body("kasa@local", true))).StatusCode.ShouldBe(HttpStatusCode.Forbidden, role);
            (await client.PostAsJsonAsync("/api/Staff/herhangi/password", new { password = "Gecici-12345" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden, role);
            (await client.DeleteAsync("/api/Staff/herhangi")).StatusCode.ShouldBe(HttpStatusCode.Forbidden, role);
        }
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
        var staff = (await admin.GetFromJsonAsync<List<StaffMemberDto>>("/api/Staff"))!;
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

    private static CreateStaffCommand Input(string email, params string[] roles) => new()
    {
        FirstName = "Ayşe",
        LastName = "Depo",
        Email = email,
        Phone = "0(532) 123 45 67",
        Title = "Depo Sorumlusu",
        BloodType = "0 Rh (+)",
        StartDate = new DateOnly(2026, 1, 5),
        Roles = [.. roles]
    };

    private static object Body(string email, bool isActive) =>
        new { firstName = "Ayşe", lastName = "Depo", email, roles = new[] { Roles.StockClerk }, isActive };

    private static async Task<CreatedStaffDto> Create(HttpClient admin, string email, params string[] roles)
    {
        var response = await admin.PostAsJsonAsync("/api/Staff", Input(email, roles));
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<CreatedStaffDto>())!;
    }

    private sealed class MeResponse
    {
        public bool MustChangePassword { get; init; }

        public List<string> Roles { get; init; } = [];
    }
}
