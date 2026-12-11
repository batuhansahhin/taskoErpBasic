using System.Net;
using System.Net.Http.Json;
using Tasko.Application.Finance.CashAccounts;
using Tasko.Application.Parties.Customers.Commands.CreateCustomer;
using Tasko.Application.SystemLogs;
using Tasko.Domain.Constants;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Infrastructure.Data;
using Tasko.Infrastructure.Logging;
using Tasko.Web.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

public class SystemLogApiTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new EArchiveEnabledFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task SavesAreRecordedWithFieldChangesAndSecretsAreMasked()
    {
        using var admin = await _factory.LoginAsAsync(Roles.Administrator);
        var created = await admin.PostAsJsonAsync("/api/CashAccounts", new SaveCashAccountCommand { Name = "Denetim Kasası", AccountType = CashAccountType.Cash });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var cash = (await created.Content.ReadFromJsonAsync<CashAccountDto>())!;
        var updated = await admin.PutAsJsonAsync($"/api/CashAccounts/{cash.Id}", new SaveCashAccountCommand { Id = cash.Id, Code = cash.Code, Name = "Denetim Kasası 2", AccountType = CashAccountType.Cash });
        updated.IsSuccessStatusCode.ShouldBeTrue(await updated.Content.ReadAsStringAsync());
        (await admin.PutAsJsonAsync("/api/e-archive-invoices/credentials", new
        {
            provider = "Qnb",
            baseUrl = "https://qnb.example",
            apiKey = "gizli-anahtar-123",
            apiSecret = "gizli-sir-456",
            companyOrSupplierId = "F1"
        })).IsSuccessStatusCode.ShouldBeTrue();

        var operations = await Operations(admin, "module=finance");
        var create = operations.Items.Single(item => item.Action == AuditActions.Create && item.Summary.Contains("Denetim Kasası") && !item.Summary.Contains("2"));
        create.ActorName.ShouldNotBe("Sistem");
        create.RequestPath.ShouldBe("/api/CashAccounts");
        var createDetail = await Detail(admin, create.CorrelationId);
        createDetail.Entries.ShouldContain(entry => entry.EntityType == "CashAccount"
            && entry.Changes.Any(change => change.Field == "Name" && change.Old == null && change.New == "Denetim Kasası"));

        var update = operations.Items.Single(item => item.Action == AuditActions.Update && item.Summary.Contains("CashAccount"));
        var change = (await Detail(admin, update.CorrelationId)).Entries.Single().Changes.ShouldHaveSingleItem();
        (change.Field, change.Old, change.New).ShouldBe(("Name", "Denetim Kasası", "Denetim Kasası 2"));

        var credential = operations.Items.Single(item => item.Summary.Contains("EArchiveCredential"));
        var credentialChanges = (await Detail(admin, credential.CorrelationId)).Entries.Single().Changes;
        credentialChanges.Single(item => item.Field == "ApiKey").ShouldSatisfyAllConditions(
            item => item.Masked.ShouldBeTrue(),
            item => item.New.ShouldBeNull());
        credentialChanges.Single(item => item.Field == "ApiSecret").Masked.ShouldBeTrue();
        using (var scope = _factory.Services.CreateScope())
        {
            var stored = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().AuditLogs.Select(log => log.Changes).ToListAsync();
            stored.ShouldAllBe(json => json == null || (!json.Contains("gizli-anahtar-123") && !json.Contains("gizli-sir-456")));
        }
    }

    [Test]
    public async Task RowsSavedInsideATransactionAreWrittenOnlyAfterCommit()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var companyId = await context.Companies.Select(company => company.Id).FirstAsync();
            await using (var rolledBack = await context.Database.BeginTransactionAsync())
            {
                context.Customers.Add(new Customer { CompanyId = companyId, Code = "AUD-RB", Name = "Geri Alınan Müşteri" });
                await context.SaveChangesAsync();
                await rolledBack.RollbackAsync();
            }

            context.ChangeTracker.Clear();
            await using var committed = await context.Database.BeginTransactionAsync();
            context.Customers.Add(new Customer { CompanyId = companyId, Code = "AUD-OK", Name = "Onaylanan Müşteri" });
            await context.SaveChangesAsync();
            (await CountAsync("Onaylanan")).ShouldBe(0, "commit öncesi yazılmaz");
            await committed.CommitAsync();
        }

        (await CountAsync("Geri Alınan")).ShouldBe(0);
        (await CountAsync("Onaylanan")).ShouldBe(1);
        using var check = _factory.Services.CreateScope();
        var log = await check.ServiceProvider.GetRequiredService<ApplicationDbContext>().AuditLogs.SingleAsync(row => row.EntityLabel!.Contains("Onaylanan"));
        (log.ActorName, log.Module, log.Action).ShouldBe(("Sistem", "parties", AuditActions.Create));
    }

    [Test]
    public async Task ErrorsAndWarningsAreLoggedOnceWithTheirSource()
    {
        using var admin = await _factory.LoginAsAsync(Roles.Administrator);
        (await admin.PostAsJsonAsync("/api/Customers", new CreateCustomerCommand { Name = "" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await admin.GetAsync("/api/system-logs/audit/yok")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await admin.PostAsync("/api/MigrationChecks/compare", new StringContent(""))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using (var clerk = await _factory.LoginAsAsync(Roles.StockClerk))
        {
            (await clerk.GetAsync("/api/Customers")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        // Beklenmeyen hata: hata yakalayıcı tam dökümü Error olarak yazar, yanıtı varsayılan işleyiciye bırakır.
        var http = new DefaultHttpContext { RequestServices = _factory.Services };
        http.Request.Path = "/api/test/boom";
        (await new ProblemDetailsExceptionHandler().TryHandleAsync(http, new InvalidOperationException("Beklenmeyen patlama"), CancellationToken.None)).ShouldBeFalse();

        var warnings = await Logs(admin, "level=Warning&pageSize=200");
        var validation = warnings.Items.Where(item => item.Source == "ValidationException").ShouldHaveSingleItem();
        (validation.StatusCode, validation.RequestPath).ShouldBe((400, "/api/Customers"));
        validation.Exception.ShouldNotBeNull().ShouldContain("Title: ");
        warnings.Items.Where(item => item.Source == "NotFoundException").ShouldHaveSingleItem().StatusCode.ShouldBe(404);
        var business = warnings.Items.Where(item => item.Source == "BusinessRuleResponse").ToList();
        business.ShouldContain(item => item.StatusCode == 400 && item.Message == "Excel dosyası gerekli.");
        business.ShouldContain(item => item.StatusCode == 403 && item.RequestPath == "/api/Customers");
        business.ShouldNotContain(item => item.RequestPath == "/api/Customers" && item.StatusCode == 400, "hata yakalayıcının yazdığı istek ikinci kez yazılmaz");
        warnings.Sources.ShouldContain("BusinessRuleResponse");
        warnings.StatusCodes.ShouldContain(403);

        var errors = await Logs(admin, "level=Error");
        var error = errors.Items.ShouldHaveSingleItem();
        (error.Message, error.StatusCode, error.Source).ShouldBe(("Beklenmeyen patlama", 500, "InvalidOperationException"));
        error.Exception.ShouldNotBeNull().ShouldContain("System.InvalidOperationException");

        (await Logs(admin, "level=Warning&statusCode=403")).Items.ShouldAllBe(item => item.StatusCode == 403);
        (await Logs(admin, "level=Warning&search=Excel")).Items.ShouldHaveSingleItem().Message.ShouldBe("Excel dosyası gerekli.");
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3)).ToString("yyyy-MM-dd");
        (await Logs(admin, $"level=Warning&dateFrom={today}&dateTo={today}")).TotalCount.ShouldBe(warnings.TotalCount);
        (await Logs(admin, "level=Warning&dateFrom=2020-01-01&dateTo=2020-01-02")).TotalCount.ShouldBe(0);
    }

    [Test]
    public async Task LoginLogoutAndExportsAreRecordedWithoutPasswords()
    {
        using var admin = await _factory.LoginAsAsync(Roles.Administrator);
        using (var anonymous = _factory.CreateClient())
        {
            (await anonymous.PostAsJsonAsync("/api/Users/login?useCookies=true", new { email = "yok@local", password = "Yanlis-Parola-1!" }))
                .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        using var clerk = await _factory.LoginAsAsync(Roles.StockClerk);
        (await clerk.PostAsJsonAsync("/api/exports", new RecordExportCommand { Screen = "stockCards", Label = "stok-kartlari", RowCount = 12, Scope = "Tümü" }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await clerk.PostAsJsonAsync("/api/Users/logout", new { })).StatusCode.ShouldBe(HttpStatusCode.OK);

        var auth = await Operations(admin, "module=auth&pageSize=100");
        auth.Items.ShouldContain(item => item.Action == AuditActions.Login && item.ActorName.StartsWith("rbac-"));
        var failed = auth.Items.Single(item => item.Action == AuditActions.LoginFailed);
        failed.ActorName.ShouldBe("yok@local");
        (await Detail(admin, failed.CorrelationId)).Entries.Single().Changes.ShouldHaveSingleItem().New.ShouldBe("Geçersiz e-posta veya şifre.");
        auth.Items.ShouldContain(item => item.Action == AuditActions.Logout);

        var export = (await Operations(admin, "action=export")).Items.ShouldHaveSingleItem();
        export.Summary.ShouldContain("stok-kartlari");
        (await Detail(admin, export.CorrelationId)).Entries.Single().Changes.ShouldContain(change => change.Field == "RowCount" && change.New == "12");

        using var scope = _factory.Services.CreateScope();
        var stored = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().AuditLogs.Select(log => log.Changes).ToListAsync();
        stored.ShouldAllBe(json => json == null || (!json.Contains("Yanlis-Parola") && !json.Contains("Rbac-Test-1234!")));
    }

    [Test]
    public async Task ServerExcelExportsAreRecordedButViewsTemplatesAndFailuresAreNot()
    {
        using var admin = await _factory.LoginAsAsync(Roles.Administrator);
        // Sipariş Excel sorgusu SQL APPLY ürettiği için SQLite'ta çalışmaz; aynı yardımcıyı kullanır, burada atlanır.
        string[] downloads =
        [
            "/api/Reports/inventory.xlsx",
            "/api/Reports/customer-balances.xlsx",
            "/api/Reports/supplier-balances.xlsx",
            "/api/Reports/sales-profit.xlsx?from=2026-01-01&to=2026-12-31",
            "/api/B2CAdmin/products/export-excel"
        ];
        foreach (var url in downloads)
        {
            var response = await admin.GetAsync(url);
            response.StatusCode.ShouldBe(HttpStatusCode.OK, url);
        }

        (await admin.GetAsync("/api/Reports/inventory")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await admin.GetAsync("/api/Customers/import-template")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await admin.GetAsync("/api/Reports/stock-extract.xlsx?stockCardId=999999")).IsSuccessStatusCode.ShouldBeFalse();

        var exports = (await Operations(admin, "action=export&pageSize=100")).Items;
        exports.Count.ShouldBe(downloads.Length);
        exports.ShouldContain(item => item.Summary.Contains("stok-envanter.xlsx"));
        exports.ShouldContain(item => item.Summary.Contains("b2c-katalog-"));

        var profit = exports.Single(item => item.Summary.Contains("satis-karlilik.xlsx"));
        (await Detail(admin, profit.CorrelationId)).Entries.Single().Changes
            .ShouldContain(change => change.Field == "Filters" && change.New!.Contains("Başlangıç: 2026-01-01"));
    }

    [Test]
    public async Task CleanupDeletesOnlyExpiredRows()
    {
        var now = DateTimeOffset.UtcNow;
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            context.SystemLogs.AddRange(
                new SystemLog { Level = SystemLogLevels.Error, Message = "eski", CreatedAt = now.AddDays(-15) },
                new SystemLog { Level = SystemLogLevels.Error, Message = "yeni", CreatedAt = now.AddDays(-13) });
            context.AuditLogs.AddRange(
                new AuditLog { CorrelationId = "eski", Action = AuditActions.Update, Module = "other", EntityType = "X", CreatedAt = now.AddDays(-181) },
                new AuditLog { CorrelationId = "yeni", Action = AuditActions.Update, Module = "other", EntityType = "X", CreatedAt = now.AddDays(-179) });
            await context.SaveChangesAsync();
        }

        var cleanup = _factory.Services.GetRequiredService<LogCleanupBackgroundService>();
        var (systemLogs, auditLogs) = await cleanup.RunOnceAsync(CancellationToken.None);
        (systemLogs, auditLogs).ShouldBe((1, 1));
        using var check = _factory.Services.CreateScope();
        var db = check.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.SystemLogs.Select(log => log.Message).ToListAsync()).ShouldBe(["yeni"]);
        (await db.AuditLogs.AnyAsync(log => log.CorrelationId == "eski")).ShouldBeFalse();
        (await db.AuditLogs.AnyAsync(log => log.CorrelationId == "yeni")).ShouldBeTrue();
    }

    [Test]
    public async Task OnlyAdministratorReadsSystemLogs()
    {
        foreach (var role in new[] { Roles.Finance, Roles.StockClerk, Roles.B2CManager })
        {
            using var client = await _factory.LoginAsAsync(role);
            (await client.GetAsync("/api/system-logs")).StatusCode.ShouldBe(HttpStatusCode.Forbidden, role);
            (await client.GetAsync("/api/system-logs/audit")).StatusCode.ShouldBe(HttpStatusCode.Forbidden, role);
        }
    }

    private async Task<int> CountAsync(string label)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().AuditLogs.CountAsync(log => log.EntityLabel != null && log.EntityLabel.Contains(label));
    }

    private static async Task<SystemLogPageDto> Logs(HttpClient client, string query)
    {
        var response = await client.GetAsync($"/api/system-logs?{query}");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<SystemLogPageDto>())!;
    }

    private static async Task<AuditOperationPageDto> Operations(HttpClient client, string query)
    {
        var response = await client.GetAsync($"/api/system-logs/audit?{query}");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<AuditOperationPageDto>())!;
    }

    private static async Task<AuditOperationDetailDto> Detail(HttpClient client, string correlationId) =>
        (await client.GetFromJsonAsync<AuditOperationDetailDto>($"/api/system-logs/audit/{correlationId}"))!;
}
