using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Tasko.ApiTests;

/// <summary>Sprint 1.7: yalnızca <c>Cors:AllowedOrigins</c> listesindeki origin'lere CORS başlığı verilir.</summary>
public class CorsApiTests
{
    private const string AllowedOrigin = "https://panel.tasko.test";
    private WebApplicationFactory<Program> _factory = null!;

    [OneTimeSetUp]
    public void SetUp() => _factory = new SqliteApiFactory().WithWebHostBuilder(builder =>
        builder.UseSetting("Cors:AllowedOrigins:0", AllowedOrigin));

    [OneTimeTearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task AllowedOriginReceivesCorsHeader()
    {
        var response = await SendPreflightAsync(AllowedOrigin);
        response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values).ShouldBeTrue();
        values!.Single().ShouldBe(AllowedOrigin);
    }

    [Test]
    public async Task UnknownOriginReceivesNoCorsHeader()
    {
        var response = await SendPreflightAsync("https://evil.example");
        response.Headers.Contains("Access-Control-Allow-Origin").ShouldBeFalse();
    }

    private async Task<HttpResponseMessage> SendPreflightAsync(string origin)
    {
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/StockCards");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        return await client.SendAsync(request);
    }
}
