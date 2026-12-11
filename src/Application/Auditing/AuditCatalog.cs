using System.Globalization;
using System.Text.Json;
using Tasko.Application.Common.Logging;

namespace Tasko.Application.Auditing;

/// <summary>İşlem geçmişi kuralları: hariç türler, atlanan teknik alanlar, hassas alan maskesi, modül eşlemesi.</summary>
public static class AuditCatalog
{
    public const int MaxValueLength = 500;
    public const int MaxLabelLength = 200;

    public const string SystemActor = "Sistem";

    /// <summary>Kendisi log olan veya başka kayıttan türeyen (defter, bakiye, kuyruk) tablolar yazılmaz.</summary>
    public static readonly IReadOnlySet<string> ExcludedTypes = new HashSet<string>(StringComparer.Ordinal)
    {
        "AuditLog", "SystemLog", "IntegrationLog", "B2CIntegrationLog", "MarketplaceStockSync",
        "StockLedgerEntry", "StockBalance", "CustomerLedgerEntry", "SupplierLedgerEntry", "BankTransaction",
        "NumberSequence", "DataProtectionKey",
        "IdentityUserToken", "IdentityUserLogin", "IdentityUserClaim", "IdentityRoleClaim"
    };

    /// <summary>Teknik ve kayıt tutma alanları; yalnız bunlar değiştiyse satır yazılmaz.</summary>
    public static readonly IReadOnlySet<string> SkippedFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "Id", "CompanyId", "Created", "CreatedBy", "LastModified", "LastModifiedBy", "RowVersion", "ConcurrencyStamp",
        "AccessFailedCount", "NormalizedEmail", "NormalizedUserName", "NormalizedName"
    };

    private static readonly string[] SensitiveParts = ["Password", "Token", "Secret", "Hash", "ApiKey"];

    private static readonly Dictionary<string, string> Modules = new(StringComparer.Ordinal)
    {
        ["StockCard"] = "inventory", ["StockCategory"] = "inventory", ["Warehouse"] = "inventory", ["StockDocument"] = "inventory",
        ["StockDocumentLine"] = "inventory", ["ProductImage"] = "inventory", ["StockCardBarcode"] = "inventory",
        ["ProductBundleItem"] = "inventory",
        ["Customer"] = "parties", ["Supplier"] = "parties", ["PartyContact"] = "parties", ["PartyAddress"] = "parties",
        ["CashAccount"] = "finance", ["BankAccount"] = "finance", ["Bank"] = "finance", ["CardCategory"] = "finance",
        ["FinanceDocument"] = "finance", ["FinanceDocumentLine"] = "finance", ["ExpenseCard"] = "finance",
        ["EArchiveCredential"] = "finance",
        ["ProductChannelPrice"] = "sales", ["Campaign"] = "sales", ["CampaignTarget"] = "sales", ["StockDocumentPayment"] = "sales",
        ["MarketplaceOrder"] = "marketplace", ["MarketplaceOrderLine"] = "marketplace", ["MarketplaceCredential"] = "marketplace",
        ["MarketplaceProductMapping"] = "marketplace",
        ["StorefrontCustomer"] = "storefront", ["StorefrontCustomerAddress"] = "storefront", ["StorefrontFavorite"] = "storefront",
        ["B2CCoupon"] = "storefront", ["Carrier"] = "storefront", ["B2CProductListing"] = "storefront",
        ["B2CCategorySetting"] = "storefront", ["B2CIntegrationConfig"] = "storefront",
        ["Company"] = "company", ["NumberSeries"] = "company",
        ["ApplicationUser"] = "staff", ["StaffProfile"] = "staff", ["IdentityUserRole"] = "staff", ["IdentityRole"] = "staff"
    };

    public static readonly IReadOnlyList<string> AllModules =
        ["inventory", "parties", "finance", "sales", "marketplace", "storefront", "company", "staff", "auth", "export", "other"];

    private static readonly string[] LabelFields = ["DocumentNo", "OrderNumber", "Code", "Name", "FirstName", "LastName", "Title", "UserName", "Email", "Iban"];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Genel tür adındaki <c>`1</c> eki atılır (IdentityUserRole`1 → IdentityUserRole).</summary>
    public static string TypeName(Type type)
    {
        var name = type.Name;
        var tick = name.IndexOf('`');
        return tick < 0 ? name : name[..tick];
    }

    public static bool IsExcluded(string typeName) => ExcludedTypes.Contains(typeName);

    public static string ModuleOf(string typeName) => Modules.GetValueOrDefault(typeName, "other");

    public static bool IsSensitive(string field) =>
        field == "SecurityStamp" || SensitiveParts.Any(part => field.Contains(part, StringComparison.OrdinalIgnoreCase));

    public static string? Format(object? value)
    {
        var text = value switch
        {
            null => null,
            string s => s,
            DateTimeOffset date => date.ToString("O", CultureInfo.InvariantCulture),
            DateTime date => date.ToString("O", CultureInfo.InvariantCulture),
            DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            bool flag => flag ? "true" : "false",
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString()
        };
        return Truncate(text, MaxValueLength);
    }

    public static string? Truncate(string? text, int max) =>
        text is null || text.Length <= max ? text : string.Concat(text.AsSpan(0, max), "…");

    /// <summary>Okunur kayıt adı: belge no, kod · ad gibi alanlardan üretilir.</summary>
    public static string? Label(Func<string, object?> value)
    {
        var parts = new List<string>();
        foreach (var field in LabelFields)
        {
            var text = value(field)?.ToString();
            if (!string.IsNullOrWhiteSpace(text) && !parts.Contains(text))
            {
                parts.Add(text);
            }

            if (parts.Count == 2)
            {
                break;
            }
        }

        return parts.Count == 0 ? null : Truncate(string.Join(" · ", parts), MaxLabelLength);
    }

    public static string? Serialize(IReadOnlyList<AuditChange>? changes) =>
        changes is null || changes.Count == 0 ? null : JsonSerializer.Serialize(changes, Json);

    public static IReadOnlyList<AuditChange> Deserialize(string? json) =>
        string.IsNullOrWhiteSpace(json) ? [] : JsonSerializer.Deserialize<List<AuditChange>>(json, Json) ?? [];
}
