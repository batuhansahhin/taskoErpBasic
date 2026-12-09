using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Numbering.Commands.UpdateCompanyProfile;
using Tasko.Application.Numbering.Queries.GetCompanyProfile;

namespace Tasko.ApiTests;

public class CompanyProfileApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task CompanyNameAndNumberPatternsAreStoredTogether()
    {
        using var client = await LoginAsync();
        var profile = await client.GetFromJsonAsync<CompanyProfileDto>("/api/Company");
        profile!.Name.ShouldBe("Varsayılan Firma");
        profile.Series.Single(item => item.Key == "Customer").NextNumber.ShouldBe("0000000002");
        profile.Series.Single(item => item.Key == "OpeningBalance").NextNumber.ShouldBe("CD-000001");
        profile.Series.Single(item => item.Key == "Collection").NextNumber.ShouldBe("TH-000001");

        var saved = await client.PutAsJsonAsync("/api/Company", new UpdateCompanyProfileCommand
        {
            Name = "LOGO LITE DESTEK GENEL",
            TaxNumber = "6090408038",
            QuantityPrecision = 1,
            PricePrecision = 2,
            Series = profile.Series.Select(item => new UpdateCompanySeriesInput
            {
                Key = item.Key,
                Prefix = item.Prefix,
                Digits = item.Digits
            }).ToList()
        });
        saved.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = await saved.Content.ReadFromJsonAsync<CompanyProfileDto>();
        updated!.Name.ShouldBe("LOGO LITE DESTEK GENEL");
        updated.TaxNumber.ShouldBe("6090408038");
        updated.QuantityPrecision.ShouldBe(1);
    }

    [Test]
    public async Task VatPriceDefaultIsStoredAndOnlyAdministratorCanChangeIt()
    {
        using var client = await LoginAsync();
        var profile = await client.GetFromJsonAsync<CompanyProfileDto>("/api/Company");
        profile!.PricesExcludeVat.ShouldBeFalse();

        var command = new UpdateCompanyProfileCommand
        {
            Name = profile.Name,
            TaxNumber = profile.TaxNumber,
            QuantityPrecision = profile.QuantityPrecision,
            PricePrecision = profile.PricePrecision,
            PricesExcludeVat = true
        };
        var saved = await client.PutAsJsonAsync("/api/Company", command);
        saved.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await saved.Content.ReadFromJsonAsync<CompanyProfileDto>())!.PricesExcludeVat.ShouldBeTrue();
        (await client.GetFromJsonAsync<CompanyProfileDto>("/api/Company"))!.PricesExcludeVat.ShouldBeTrue();

        using var finance = await _factory.LoginAsAsync("Finance");
        (await finance.PutAsJsonAsync("/api/Company", command with { PricesExcludeVat = false })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private async Task<HttpClient> LoginAsync()
    {
        var client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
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
}
