using Tasko.Domain.Finance;

namespace Tasko.Domain.Entities;

/// <summary>
/// Tüm finans fişlerinin tek belgesi (tahsilat, tediye, gelen/gönderilen havale, virman, cari devir, masraf).
/// Taslak deftere yazmaz; <see cref="Post"/> tip kuralını ve borç = alacak denkliğini doğrular.
/// </summary>
public class FinanceDocument : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public FinanceDocumentType DocumentType { get; set; }

    public string DocumentNo { get; set; } = string.Empty;

    public DateOnly DocumentDate { get; set; }

    public string? Description { get; set; }

    public DocumentStatus Status { get; private set; } = DocumentStatus.Draft;

    public DateTimeOffset? PostedAt { get; private set; }

    /// <summary>Mağaza satışının otomatik tahsilat fişinde satış fişi.</summary>
    public int? SourceStockDocumentId { get; set; }

    public StockDocument? SourceStockDocument { get; set; }

    public Company Company { get; set; } = null!;

    public List<FinanceDocumentLine> Lines { get; private set; } = [];

    public decimal TotalDebit => Lines.Sum(line => line.Debit);

    public decimal TotalCredit => Lines.Sum(line => line.Credit);

    public static FinanceDocument CreateDraft(int companyId, FinanceDocumentType documentType, string documentNo, DateOnly documentDate, string? description)
    {
        FinancePostingRules.For(documentType);
        return new FinanceDocument
        {
            CompanyId = companyId,
            DocumentType = documentType,
            DocumentNo = documentNo,
            DocumentDate = documentDate,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            Status = DocumentStatus.Draft
        };
    }

    public FinanceDocumentLine AddLine(
        FinanceAccountKind kind, int accountId, FinanceSide side, decimal amount, bool isHeader = false, string? note = null, decimal? vatRate = null)
    {
        if (Status != DocumentStatus.Draft)
        {
            throw new DocumentPostingException("İşlenmiş fişe satır eklenemez.");
        }

        if (amount <= 0)
        {
            throw new DocumentPostingException("Tutar sıfırdan büyük olmalı.");
        }

        if (accountId <= 0)
        {
            throw new DocumentPostingException("Satırda kart seçilmeli.");
        }

        if (vatRate is decimal rate && (rate < 0 || rate > 100))
        {
            throw new DocumentPostingException("KDV oranı 0 ile 100 arasında olmalı.");
        }

        if (vatRate is not null && kind != FinanceAccountKind.Expense)
        {
            throw new DocumentPostingException("KDV yalnız masraf satırında girilir.");
        }

        var line = new FinanceDocumentLine
        {
            AccountKind = kind,
            IsHeader = isHeader,
            CustomerId = kind == FinanceAccountKind.Customer ? accountId : null,
            SupplierId = kind == FinanceAccountKind.Supplier ? accountId : null,
            CashAccountId = kind == FinanceAccountKind.Cash ? accountId : null,
            BankAccountId = kind == FinanceAccountKind.Bank ? accountId : null,
            ExpenseCardId = kind == FinanceAccountKind.Expense ? accountId : null,
            VatRate = vatRate,
            VatAmount = vatRate is decimal r ? decimal.Round(amount * r / (100 + r), 2, MidpointRounding.AwayFromZero) : null,
            Debit = side == FinanceSide.Debit ? amount : 0m,
            Credit = side == FinanceSide.Credit ? amount : 0m,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim()
        };
        Lines.Add(line);
        return line;
    }

    /// <summary>Taslak satırlarını siler; yalnız taslak fişte.</summary>
    public void ClearLines()
    {
        if (Status != DocumentStatus.Draft)
        {
            throw new DocumentPostingException("İşlenmiş fiş değiştirilemez.");
        }

        Lines.Clear();
    }

    /// <summary>Tip kuralını ve denkliği doğrular, fişi işlenmiş yapar. Cari defter satırlarını çağıran yazar.</summary>
    public void Post(DateTimeOffset postedAt)
    {
        if (Status == DocumentStatus.Posted)
        {
            throw new DocumentPostingException("Fiş zaten işlendi.");
        }

        Validate();
        Status = DocumentStatus.Posted;
        PostedAt = postedAt;
    }

    /// <summary>Tip kuralı: başlık satırı, detay türleri ve tarafları, denklik.</summary>
    public void Validate()
    {
        var rule = FinancePostingRules.For(DocumentType);
        if (Lines.Count == 0)
        {
            throw new DocumentPostingException("Satırsız fiş işlenemez.");
        }

        if (rule.HasHeader)
        {
            var headers = Lines.Where(line => line.IsHeader).ToList();
            if (headers.Count != 1)
            {
                throw new DocumentPostingException("Fişte tek bir kasa/banka başlık satırı olmalı.");
            }

            var header = headers[0];
            if (!rule.HeaderKinds.Contains(header.AccountKind) || Side(header) != rule.HeaderSide)
            {
                throw new DocumentPostingException("Başlık satırının kartı veya borç/alacak tarafı fiş tipine uymuyor.");
            }

            var details = Lines.Where(line => !line.IsHeader).ToList();
            if (details.Count == 0)
            {
                throw new DocumentPostingException(DocumentType is FinanceDocumentType.Expense or FinanceDocumentType.ExpenseRefund ? "Fişte en az bir masraf satırı olmalı." : "Fişte en az bir cari satırı olmalı.");
            }

            if (details.Any(line => !rule.DetailKinds.Contains(line.AccountKind) || Side(line) != rule.DetailSide))
            {
                throw new DocumentPostingException("Detay satırının kartı veya borç/alacak tarafı fiş tipine uymuyor.");
            }
        }
        else
        {
            if (Lines.Any(line => line.IsHeader))
            {
                throw new DocumentPostingException("Bu fiş tipinde başlık satırı olmaz.");
            }

            if (Lines.Any(line => !rule.DetailKinds.Contains(line.AccountKind)))
            {
                throw new DocumentPostingException("Satırın kartı fiş tipine uymuyor.");
            }

            if (rule.RequiresBalance && Lines.Count < 2)
            {
                throw new DocumentPostingException("Virman en az iki satır ister.");
            }
        }

        if (rule.RequiresBalance && TotalDebit != TotalCredit)
        {
            throw new DocumentPostingException($"Fiş dengeli değil: borç {TotalDebit:0.##} ≠ alacak {TotalCredit:0.##}.");
        }
    }

    private static FinanceSide Side(FinanceDocumentLine line) => line.Debit > 0 ? FinanceSide.Debit : FinanceSide.Credit;
}
