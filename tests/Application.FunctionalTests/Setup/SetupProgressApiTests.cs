using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Inventory.StockEntries;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Application.Inventory.StockEntries.Queries.GetStockEntryLookups;
using Tasko.Application.Setup;
using Tasko.Domain.Enums;
using Tasko.Domain.Constants;
using Tasko.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

public class SetupProgressApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task StepsFollowTheSetupOrderAndWarnWhenAnEarlierStepIsMissing()
    {
        using var admin = await _factory.LoginAsAsync(Roles.Administrator);
        await SetCompanyAsync(taxNumber: null);

        var progress = await Progress(admin);
        progress.Steps.Select(step => step.Key).ShouldBe(
            ["firma", "personel", "stok-karti", "depo-devir", "cari", "kasa-banka", "ilk-alim", "ilk-satis", "e-belge"]);
        progress.Steps.Select(step => step.Order).ShouldBe(Enumerable.Range(1, 9));
        var company = progress.Steps.Single(step => step.Key == "firma");
        company.IsDone.ShouldBeFalse();
        company.Path.ShouldBe("/ayarlar/sirket");

        // Kurulum demo kartları ve carileri tohumlar: firma bilgisi eksikken bu adımlar sıra dışıdır.
        var cards = progress.Steps.Single(step => step.Key == "stok-karti");
        cards.IsDone.ShouldBeTrue();
        cards.OutOfOrder.ShouldBeTrue();
        progress.Warnings.ShouldContain(warning => warning.Contains("\"Stok kartları\"") && warning.Contains("Firma bilgileri"));
        progress.Steps.Single(step => step.Key == "personel").IsOptional.ShouldBeTrue();
        progress.IsComplete.ShouldBeFalse();

        await SetCompanyAsync(taxNumber: "1234567890");
        progress = await Progress(admin);
        progress.Steps.Single(step => step.Key == "firma").IsDone.ShouldBeTrue();
        progress.Steps.Single(step => step.Key == "stok-karti").OutOfOrder.ShouldBeFalse();
        // Demo kurulum açılış stoğunu devir fişiyle işler; kasa/banka açılmadan sıra bozulmaz.
        progress.Steps.Single(step => step.Key == "depo-devir").IsDone.ShouldBeTrue();
        progress.Steps.Single(step => step.Key == "kasa-banka").IsDone.ShouldBeFalse();
        progress.Warnings.ShouldBeEmpty();

        // Kasa/banka açılmadan ilk alım yapılırsa uyarı çıkar.
        var lookups = await admin.GetFromJsonAsync<StockEntryLookupsDto>("/api/StockEntries/lookups");
        var receipt = await admin.PostAsJsonAsync("/api/StockEntries", new CreateStockEntryCommand
        {
            DocumentType = StockDocumentType.ManualEntry,
            DocumentDate = new DateOnly(2026, 12, 10),
            WarehouseId = lookups!.Warehouses[0].Id,
            Lines = [new StockEntryLineInput { StockCardId = lookups.StockCards[0].Id, Quantity = 2m, UnitCost = 10m }]
        });
        receipt.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await admin.PostAsync($"/api/StockEntries/{await receipt.Content.ReadFromJsonAsync<int>()}/post", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        progress = await Progress(admin);
        var purchase = progress.Steps.Single(step => step.Key == "ilk-alim");
        purchase.IsDone.ShouldBeTrue();
        purchase.OutOfOrder.ShouldBeTrue();
        progress.Warnings.ShouldHaveSingleItem().ShouldContain("Kasa ve banka");
        progress.CompletedSteps.ShouldBe(progress.Steps.Count(step => step.IsDone && !step.IsOptional));
        progress.RequiredSteps.ShouldBe(8);
    }

    [Test]
    public async Task OnlyAdministratorSeesSetupProgress()
    {
        foreach (var role in new[] { Roles.Finance, Roles.StockClerk, Roles.B2CManager })
        {
            using var client = await _factory.LoginAsAsync(role);
            (await client.GetAsync("/api/Setup/progress")).StatusCode.ShouldBe(HttpStatusCode.Forbidden, role);
        }
    }

    private static async Task<SetupProgressDto> Progress(HttpClient client) =>
        (await client.GetFromJsonAsync<SetupProgressDto>("/api/Setup/progress"))!;

    private async Task SetCompanyAsync(string? taxNumber)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var company = await context.Companies.OrderBy(item => item.Id).FirstAsync();
        company.TaxNumber = taxNumber;
        company.TaxOffice = "Kadıköy";
        company.ContactAddress = "Moda Cd. 1, İstanbul";
        await context.SaveChangesAsync();
    }
}
