using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

/// <summary>
/// Finans fişi tipi. Tüm tipler tek <c>FinanceDocument</c> tablosunda tutulur; değerler kaydırılmaz, yeni tip açık sayıyla sona eklenir.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum FinanceDocumentType
{
    /// <summary>Tahsilat makbuzu: kasa borç, cari alacak.</summary>
    Collection = 1,

    /// <summary>Tediye makbuzu: kasa alacak, cari borç.</summary>
    Payment = 2,

    /// <summary>Gelen havale: banka borç, cari alacak.</summary>
    IncomingTransfer = 3,

    /// <summary>Gönderilen havale: banka alacak, cari borç.</summary>
    OutgoingTransfer = 4,

    /// <summary>Virman: kasa, banka ve cari hesaplar arasında borç = alacak.</summary>
    Virement = 5,

    /// <summary>Cari devir: müşteri, tedarikçi, kasa ve banka açılış bakiyesi; denklik aranmaz.</summary>
    Opening = 6,

    /// <summary>Masraf fişi: kasa, banka veya tedarikçi alacak; masraf kartı borç (detayda KDV, bilgi amaçlı).</summary>
    Expense = 7,

    /// <summary>
    /// Masraf iadesi: kasa, banka, tedarikçi veya müşteri borç; masraf kartı alacak. Ör. iade edilen pazaryeri siparişinde
    /// pazaryerinin geri verdiği komisyon (Sprint 9.1).
    /// </summary>
    ExpenseRefund = 8
}
