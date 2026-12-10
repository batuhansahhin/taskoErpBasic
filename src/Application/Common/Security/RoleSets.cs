using Tasko.Domain.Constants;

namespace Tasko.Application.Common.Security;

/// <summary>
/// Rol × modül matrisi (docs/RBAC-MATRIX.md). Her ERP command/query bu kümelerden birini
/// <c>[Authorize(Roles = RoleSets.X)]</c> ile taşır. Değerler virgülle ayrılır, boşluk içermez.
/// </summary>
public static class RoleSets
{
    /// <summary>Firma ve personel yönetimi.</summary>
    public const string Admin = Roles.Administrator;

    /// <summary>Paneldeki tüm personel rolleri.</summary>
    public const string AllStaff = Roles.Administrator + "," + Roles.StockClerk + "," + Roles.Finance + "," + Roles.B2CManager;

    /// <summary>Patron karar ekranı.</summary>
    public const string Dashboard = Roles.Administrator + "," + Roles.Finance;

    /// <summary>Stok tanımları okuma (kart, kategori, depo, ürün arama).</summary>
    public const string InventoryRead = AllStaff;

    /// <summary>Stok tanımları yazma.</summary>
    public const string InventoryWrite = Roles.Administrator + "," + Roles.StockClerk;

    /// <summary>Stok hareketleri (giriş, çıkış, sayım, fire, iade) okuma ve yazma.</summary>
    public const string StockMovements = Roles.Administrator + "," + Roles.StockClerk;

    /// <summary>Stok raporları (stok ekstresi, envanter değeri, stok defteri).</summary>
    public const string StockReports = Roles.Administrator + "," + Roles.StockClerk + "," + Roles.Finance;

    /// <summary>Müşteri/tedarikçi okuma.</summary>
    public const string PartiesRead = Roles.Administrator + "," + Roles.Finance + "," + Roles.B2CManager;

    /// <summary>Müşteri/tedarikçi yazma, tahsilat, ödeme, açılış bakiyesi.</summary>
    public const string PartiesWrite = Roles.Administrator + "," + Roles.Finance;

    /// <summary>Kasa kapanışı, e-arşiv, finans raporları.</summary>
    public const string Finance = Roles.Administrator + "," + Roles.Finance;

    /// <summary>Pazaryeri, kanal fiyatı, kampanya, sipariş yazma ve B2C yönetimi.</summary>
    public const string Channels = Roles.Administrator + "," + Roles.B2CManager;

    /// <summary>Mağaza satış fişi: kasiyer stok sorumlusu veya finans olabilir (Sprint 5).</summary>
    public const string StoreSales = Roles.Administrator + "," + Roles.StockClerk + "," + Roles.Finance;

    /// <summary>Pazaryeri hakedişleri (Sprint 8.3): kanal yönetimi ve finans birlikte izler.</summary>
    public const string Settlements = Roles.Administrator + "," + Roles.B2CManager + "," + Roles.Finance;

    /// <summary>Sipariş havuzu ve paketleme okuma.</summary>
    public const string OrdersRead = Roles.Administrator + "," + Roles.B2CManager + "," + Roles.StockClerk;
}
