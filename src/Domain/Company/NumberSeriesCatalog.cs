namespace Tasko.Domain.Numbering;

public static class NumberSeriesCatalog
{
    public static readonly NumberSeriesDefault[] Defaults =
    [
        new("Customer", "Müşteri kartı", string.Empty, 10),
        new("Supplier", "Tedarikçi kartı", string.Empty, 10),
        new("OpeningBalance", "Cari devir", "CD", 6),
        new("Collection", "Tahsilat", "TH", 6),
        new("SupplierPayment", "Tedarikçi ödeme", "OD", 6),
        new("BankAccount", "Banka hesabı", "102.01", 4),
        new("Bank", "Banka kartı", "BNK", 4),
        new("CashAccount", "Kasa kartı", string.Empty, 10),
        new("BankOpening", "Banka açılış", "BD", 6),
        new("BankIn", "Gelen havale", "GH", 6),
        new("BankOut", "Gönderilen havale", "OH", 6),
        new("Virement", "Virman", "VR", 6),
        new("Expense", "Masraf fişi", "MF", 6),
        new("ExpenseRefund", "Masraf iadesi", "MI", 6),
        new("ExpenseCard", "Masraf kartı", "770", 4)
    ];

    public static string Format(string? prefix, int digits, int number)
    {
        if (number < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(number), "Sıra 1 ile başlar.");
        }

        if (digits is < 1 or > 10)
        {
            throw new ArgumentOutOfRangeException(nameof(digits), "Hane 1 ile 10 arasında olmalı.");
        }

        var body = number.ToString().PadLeft(digits, '0');
        return string.IsNullOrEmpty(prefix) ? body : $"{prefix}-{body}";
    }
}

public readonly record struct NumberSeriesDefault(string Key, string Title, string Prefix, int Digits);
