using Tasko.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;

namespace Tasko.ApiTests;

/// <summary>
/// Sprint 2.5: firma kapsamlı her tablo <c>CompanyId</c> ile başlayan bir index taşır ve belge numaraları
/// firma içinde tekildir. Yeni entity eklendiğinde bu kurallar unutulursa test kırılır.
/// </summary>
public class ModelHygieneTests
{
    private SqliteApiFactory _factory = null!;
    private IModel _model = null!;
    private IServiceScope _scope = null!;

    [OneTimeSetUp]
    public void SetUp()
    {
        _factory = new SqliteApiFactory();
        _scope = _factory.Services.CreateScope();
        _model = _scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Model;
    }

    [OneTimeTearDown]
    public async Task TearDown()
    {
        _scope.Dispose();
        await _factory.DisposeAsync();
    }

    /// <summary>
    /// Kök tablo <c>CompanyId</c> ile başlayan index taşır. Firmaya bir üst kayıt üzerinden bağlı alt tablolar
    /// (örn. stok kartı fiyatı) o üst kaydın FK'si ile başlayan index'le yetinir.
    /// </summary>
    [Test]
    public void EveryCompanyScopedTableIsIndexedByCompanyOrScopedParent()
    {
        var missing = _model.GetEntityTypes()
            .Where(type => !type.IsOwned() && type.FindProperty("CompanyId") is not null)
            .Where(type => !type.GetIndexes().Any(index => LeadsWithCompanyScope(type, index.Properties[0])))
            .Select(type => type.ClrType.Name)
            .ToList();

        missing.ShouldBeEmpty();
    }

    /// <summary>
    /// Belge numarası kaynak belgede seri (belge tipi) içinde tekildir. Cari ve banka hareketlerindeki
    /// <c>DocumentNo</c> kaynak belgeye referanstır; tekil olması beklenmez.
    /// </summary>
    [Test]
    public void StockDocumentNumbersAreUniquePerCompanyAndSeries()
    {
        var stockDocument = _model.GetEntityTypes().Single(type => type.ClrType.Name == "StockDocument");
        stockDocument.GetIndexes().ShouldContain(index => index.IsUnique
            && index.Properties.Select(property => property.Name).SequenceEqual(new[] { "CompanyId", "DocumentType", "DocumentNo" }));
    }

    [Test]
    public void CouponCodesAreUniquePerCompany()
    {
        var coupon = _model.GetEntityTypes().Single(type => type.ClrType.Name == "B2CCoupon");
        coupon.GetIndexes().ShouldContain(index => index.IsUnique
            && index.Properties.Select(property => property.Name).SequenceEqual(new[] { "CompanyId", "Code" }));
    }

    private static bool LeadsWithCompanyScope(IEntityType type, IProperty first)
    {
        if (first.Name == "CompanyId")
        {
            return true;
        }

        return type.GetForeignKeys().Any(foreignKey => foreignKey.Properties[0] == first
            && foreignKey.PrincipalEntityType.FindProperty("CompanyId") is not null);
    }
}
