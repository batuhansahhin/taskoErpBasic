using System.Net;
using Tasko.Application.Common;
using Tasko.Domain.Constants;
using Tasko.Domain.Entities;
using Tasko.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

/// <summary>Sprint 2.6: kurulum başına tek firma; tüm firma kapsamlı kayıtlar o firmaya aittir.</summary>
public class SingleCompanyTests
{
    private SqliteApiFactory _factory = null!;

    [SetUp]
    public void SetUp() => _factory = new SqliteApiFactory();

    [TearDown]
    public async Task TearDown() => await _factory.DisposeAsync();

    [Test]
    public async Task EveryCompanyScopedRowBelongsToTheSingleCompany()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var companyId = await CompanyScope.RequireIdAsync(db, CancellationToken.None);

        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync();
        var foreign = new List<string>();
        foreach (var type in db.Model.GetEntityTypes().Where(type => !type.IsOwned() && type.FindProperty("CompanyId") is not null))
        {
            await using var command = connection.CreateCommand();
            command.CommandText = $"SELECT COUNT(*) FROM \"{type.GetTableName()}\" WHERE \"CompanyId\" <> {companyId}";
            var count = Convert.ToInt32(await command.ExecuteScalarAsync());
            if (count > 0)
            {
                foreign.Add($"{type.ClrType.Name}: {count}");
            }
        }

        foreign.ShouldBeEmpty();
    }

    [Test]
    public async Task SecondCompanyStopsRequestsInsteadOfMixingData()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Companies.Add(new Company { Code = "002", Name = "İkinci Firma" });
            await db.SaveChangesAsync();

            var error = await Should.ThrowAsync<InvalidOperationException>(() => CompanyScope.RequireIdAsync(db, CancellationToken.None));
            error.Message.ShouldBe(CompanyScope.SingleCompanyViolation);
        }

        using var client = await _factory.LoginAsAsync(Roles.Administrator);
        (await client.GetAsync("/api/StockCards")).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
    }
}
