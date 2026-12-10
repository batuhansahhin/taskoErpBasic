using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Shouldly;
using Tasko.Application.Common.Security;

namespace Tasko.Application.UnitTests.Architecture;

/// <summary>
/// Sprint 7.9: menüde görünen her ekran, açılışta çağırdığı API isteğinin rollerini aşmaz.
/// Aksi halde kullanıcı menüden açtığı ekranda 403 görür (ölü link).
/// </summary>
public partial class MenuRoleAlignmentTests
{
    // Menü yolu → ekranın açılışta çağırdığı istek (ya da Identity uçları için doğrudan rol kümesi).
    private static readonly Dictionary<string, string> ScreenRequests = new()
    {
        [""] = "GetOwnerDashboardQuery",
        ["/stok/kartlar"] = "GetStockCardsQuery",
        ["/stok/kategoriler"] = "GetStockCategoriesQuery",
        ["/stok/depolar"] = "GetWarehousesQuery",
        ["/stok/devir-giris"] = "GetStockEntriesQuery",
        ["/stok/mal-kabul"] = "GetStockEntriesQuery",
        ["/stok/sayim"] = "GetStockEntriesQuery",
        ["/satis/magaza"] = "GetStoreSalesQuery",
        ["/pazaryeri/siparisler"] = "GetMarketplaceOrdersQuery",
        ["/pazaryeri/paketleme"] = "GetPackingLabelsQuery",
        ["/stok/iade"] = "GetStockEntriesQuery",
        ["/finans/earsiv"] = "GetEArchivePoolQuery",
        ["/stok/kanal-fiyatlari"] = "GetChannelPricesQuery",
        ["/stok/kampanyalar"] = "GetCampaignsQuery",
        ["/b2c/siparisler"] = "GetB2COrdersQuery",
        ["/b2c/katalog"] = "GetB2CCatalogQuery",
        ["/b2c/kategoriler"] = "GetB2CStorefrontCategoriesQuery",
        ["/b2c/kuponlar"] = "GetB2CCouponsQuery",
        ["/b2c/tasiyicilar"] = "GetCarriersQuery",
        ["/b2c/musteriler"] = "GetB2CCustomersQuery",
        ["/b2c/ayarlar"] = "GetB2CSettingsQuery",
        ["/b2c/parametreler"] = "GetB2CSystemParametersQuery",
        ["/b2c/entegrasyon"] = "GetB2CIntegrationQuery",
        ["/b2c/sorgular"] = "GetB2CIntegrationLogsQuery",
        ["/pazaryeri/magazalar"] = "GetMarketplaceCredentialsQuery",
        ["/pazaryeri/esleme"] = "GetMarketplaceMappingsQuery",
        ["/pazaryeri/hakedisler"] = "GetMarketplaceSettlementsQuery",
        ["/pazaryeri/servis-loglari"] = "GetIntegrationLogsQuery",
        ["/pazaryeri/simulator"] = "roles:" + RoleSets.Admin,
        ["/finans/musteriler"] = "GetCustomersQuery",
        ["/finans/tedarikciler"] = "GetSuppliersQuery",
        ["/finans/kasalar"] = "GetCashAccountsQuery",
        ["/finans/bankalar"] = "GetBankAccountsQuery",
        ["/finans/masraf-kartlari"] = "GetExpenseCardsQuery",
        ["/finans/fisler"] = "GetFinanceDocumentsQuery",
        ["/stok/defter"] = "GetStockLedgerQuery",
        ["/raporlar/envanter"] = "GetInventoryValuationQuery",
        ["/raporlar/ekstre"] = "GetStockExtractQuery",
        ["/finans/cari-hareketler"] = "GetPartyTransactionsQuery",
        ["/raporlar/cari"] = "GetCustomerBalancesQuery",
        ["/raporlar/karlilik"] = "GetSalesProfitQuery",
        ["/firma/sirket"] = "GetCompanyProfileQuery",
        ["/ayarlar/kurulum"] = "GetSetupProgressQuery",
        ["/ayarlar/goc-dogrulama"] = "GetMigrationChecksQuery",
        ["/firma/kaliplar"] = "GetCompanyProfileQuery",
        // Kişisel tercih sayfası; API çağırmaz.
        ["/ayarlar/gorunum"] = "roles:" + RoleSets.AllStaff,
        ["/ayarlar/kullanicilar"] = "roles:" + RoleSets.Admin,
        ["/finans/banka-kartlari"] = "GetBanksQuery",
    };

    [Test]
    public void EveryMenuScreenIsOpenOnlyToRolesItsApiAllows()
    {
        var source = File.ReadAllText(NavigationFile());
        var constants = RoleConstant().Matches(source)
            .ToDictionary(match => match.Groups["name"].Value, match => ParseList(match.Groups["list"].Value));
        var requests = typeof(RoleSets).Assembly.GetTypes()
            .Where(type => type.GetCustomAttributes<AuthorizeAttribute>().Any())
            .ToDictionary(type => type.Name, type => type, StringComparer.Ordinal);

        var leaves = MenuLeaf().Matches(source).ToList();
        leaves.Count.ShouldBeGreaterThan(30);

        var problems = new List<string>();
        foreach (var leaf in leaves)
        {
            var path = leaf.Groups["path"].Value;
            var rolesText = leaf.Groups["roles"].Value;
            if (string.IsNullOrEmpty(rolesText))
            {
                problems.Add($"{path}: menü öğesinde rol yok");
                continue;
            }

            var menuRoles = rolesText.StartsWith('[') ? ParseList(rolesText) : constants[rolesText];
            if (!ScreenRequests.TryGetValue(path, out var request))
            {
                problems.Add($"{path}: ekranın isteği testte eşlenmemiş");
                continue;
            }

            var apiRoles = request.StartsWith("roles:", StringComparison.Ordinal)
                ? request["roles:".Length..].Split(',').ToHashSet()
                : RolesOf(requests, request);
            var extra = menuRoles.Except(apiRoles).ToList();
            if (extra.Count > 0)
            {
                problems.Add($"{path}: menü {string.Join('+', extra)} rolüne açık, {request} izin vermiyor");
            }
        }

        problems.ShouldBeEmpty();
    }

    private static HashSet<string> RolesOf(Dictionary<string, Type> requests, string name)
    {
        requests.TryGetValue(name, out var type).ShouldBeTrue($"{name} bulunamadı");
        return type!.GetCustomAttributes<AuthorizeAttribute>()
            .SelectMany(attribute => attribute.Roles.Split(',', StringSplitOptions.RemoveEmptyEntries))
            .ToHashSet();
    }

    private static HashSet<string> ParseList(string list) =>
        Regex.Matches(list, "'([A-Za-z0-9]+)'").Select(match => match.Groups[1].Value).ToHashSet();

    private static string NavigationFile()
    {
        var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Tasko.slnx")))
        {
            directory = directory.Parent;
        }

        directory.ShouldNotBeNull("Depo kökü bulunamadı");
        return Path.Combine(directory.FullName, "src", "Web", "ClientApp", "src", "app", "navigation.ts");
    }

    [GeneratedRegex(@"const (?<name>\w+) = (?<list>\[[^\]]*\]);")]
    private static partial Regex RoleConstant();

    [GeneratedRegex(@"to: panelPath\((?:'(?<path>[^']*)')?\)(?:, roles: (?<roles>\w+|\[[^\]]*\]))?")]
    private static partial Regex MenuLeaf();
}
