namespace Tasko.Domain.Entities;

/// <summary>
/// Finans fişi satırı. Tam olarak bir kart (müşteri, tedarikçi, kasa veya banka) taşır ve borç ya da alacak tarafına yazılır.
/// İşlenmiş fişin kasa/banka satırları kasa ve banka bakiyesinin kaynağıdır.
/// </summary>
public class FinanceDocumentLine : BaseEntity
{
    public int FinanceDocumentId { get; set; }

    public FinanceAccountKind AccountKind { get; set; }

    /// <summary>Başlık satırı: tahsilat/tediye kasası, havale bankası.</summary>
    public bool IsHeader { get; set; }

    public int? CustomerId { get; set; }

    public int? SupplierId { get; set; }

    public int? CashAccountId { get; set; }

    public int? BankAccountId { get; set; }

    public int? ExpenseCardId { get; set; }

    public decimal Debit { get; set; }

    public decimal Credit { get; set; }

    /// <summary>Masraf satırında KDV oranı (%). Tutar KDV dahildir; KDV ayrı hesaba yazılmaz, bilgi amaçlıdır.</summary>
    public decimal? VatRate { get; set; }

    /// <summary>KDV dahil tutarın içindeki KDV: tutar × oran / (100 + oran), 2 hane.</summary>
    public decimal? VatAmount { get; set; }

    public string? Note { get; set; }

    public FinanceDocument FinanceDocument { get; set; } = null!;

    public Customer? Customer { get; set; }

    public Supplier? Supplier { get; set; }

    public CashAccount? CashAccount { get; set; }

    public BankAccount? BankAccount { get; set; }

    public ExpenseCard? ExpenseCard { get; set; }

    public int AccountId => AccountKind switch
    {
        FinanceAccountKind.Customer => CustomerId ?? 0,
        FinanceAccountKind.Supplier => SupplierId ?? 0,
        FinanceAccountKind.Cash => CashAccountId ?? 0,
        FinanceAccountKind.Bank => BankAccountId ?? 0,
        FinanceAccountKind.Expense => ExpenseCardId ?? 0,
        _ => 0
    };

    /// <summary>Borç − alacak.</summary>
    public decimal Net => Debit - Credit;
}
