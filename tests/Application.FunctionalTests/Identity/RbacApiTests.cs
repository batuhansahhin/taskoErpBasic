using System.Net;
using System.Net.Http.Json;
using Tasko.Domain.Constants;

namespace Tasko.ApiTests;

/// <summary>
/// Rol × modül matrisi (docs/RBAC-MATRIX.md). İki katman doğrulanır:
/// endpoint grubu politikası (Web) ve request rol kümesi (Application).
/// </summary>
public class RbacApiTests
{
    private SqliteApiFactory _factory = null!;

    [OneTimeSetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [OneTimeTearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    private static readonly object[] AllowedReads =
    [
        new object[] { Roles.Administrator, "/api/Company" },
        new object[] { Roles.Finance, "/api/Dashboard" },
        new object[] { Roles.B2CManager, "/api/StockCards" },
        new object[] { Roles.Finance, "/api/Warehouses" },
        new object[] { Roles.StockClerk, "/api/StockEntries?documentType=ManualEntry" },
        new object[] { Roles.Finance, "/api/Customers" },
        new object[] { Roles.B2CManager, "/api/Suppliers" },
        new object[] { Roles.Finance, "/api/cash-closes/history" },
        new object[] { Roles.StockClerk, "/api/Reports/inventory" },
        new object[] { Roles.Finance, "/api/Reports/customer-balances" },
        new object[] { Roles.B2CManager, "/api/marketplace-credentials" },
        new object[] { Roles.StockClerk, "/api/orders/excel-template" },
        new object[] { Roles.Administrator, "/api/Staff" },
        new object[] { Roles.StockClerk, "/api/Staff/me" },
    ];

    private static readonly object[] ForbiddenReads =
    [
        new object[] { Roles.Finance, "/api/Company" },
        new object[] { Roles.StockClerk, "/api/Dashboard" },
        new object[] { Roles.Finance, "/api/StockEntries?documentType=ManualEntry" },
        new object[] { Roles.StockClerk, "/api/Customers" },
        new object[] { Roles.B2CManager, "/api/cash-closes/history" },
        new object[] { Roles.StockClerk, "/api/Reports/customer-balances" },
        new object[] { Roles.Finance, "/api/marketplace-credentials" },
        new object[] { Roles.Finance, "/api/orders/excel-template" },
        new object[] { Roles.Finance, "/api/Staff" },
    ];

    [TestCaseSource(nameof(AllowedReads))]
    public async Task RoleInMatrixIsAllowed(string role, string url)
    {
        using var client = await _factory.LoginAsAsync(role);
        var response = await client.GetAsync(url);
        response.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);
        response.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden);
        ((int)response.StatusCode).ShouldBeLessThan(500);
    }

    [TestCaseSource(nameof(ForbiddenReads))]
    public async Task RoleOutsideMatrixIsForbidden(string role, string url)
    {
        using var client = await _factory.LoginAsAsync(role);
        var response = await client.GetAsync(url);
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [TestCase(Roles.B2CManager, "/api/StockCards")]
    [TestCase(Roles.B2CManager, "/api/Suppliers")]
    [TestCase(Roles.Finance, "/api/Warehouses")]
    public async Task ReadOnlyRoleCannotWrite(string role, string url)
    {
        // Endpoint grubu okuma için açık; yazma request'i Application katmanında 403 döner.
        using var client = await _factory.LoginAsAsync(role);
        var response = await client.PostAsJsonAsync(url, new { });
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task UserWithoutRoleIsForbiddenOnErpModules()
    {
        using var client = await _factory.LoginAsAsync();
        (await client.GetAsync("/api/StockCards")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await client.GetAsync("/api/Staff/me")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [TestCase("/api/StockCards")]
    [TestCase("/api/Customers")]
    [TestCase("/api/Staff/me")]
    public async Task AnonymousIsUnauthorized(string url)
    {
        using var client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await client.GetAsync(url);
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
