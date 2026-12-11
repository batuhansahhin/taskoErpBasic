using Tasko.Domain.Enums;
using Tasko.Domain.Inventory;

namespace Tasko.Domain.Entities;

public class StockDocument : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public StockDocumentType DocumentType { get; set; }

    public string DocumentNo { get; set; } = string.Empty;

    public DateOnly DocumentDate { get; set; }

    public int WarehouseId { get; set; }

    public int? TargetWarehouseId { get; set; }

    public string? Description { get; set; }

    public int? MovementSign { get; set; }

    public int? CustomerId { get; set; }

    public int? SupplierId { get; set; }

    /// <summary>İade fişinin bağlı olduğu satış belgesi (Sprint 9.1). Satıştan iade bu belgenin satırlarıyla sınırlıdır.</summary>
    public int? SourceDocumentId { get; set; }

    /// <summary>Belge oluşurken cari kartın birincil adresinden kopyalanır.</summary>
    public string? PartyAddressText { get; set; }

    public DocumentStatus Status { get; private set; } = DocumentStatus.Draft;

    public DateTimeOffset? PostedAt { get; private set; }

    public bool IsInvoiced { get; set; }

    public string? InvoiceNo { get; set; }

    public EArchiveProvider? EArchiveProvider { get; set; }

    /// <summary>Sprint 9.2: son iptal edilen e-arşiv fatura numarası; iptalden sonra belge havuza döner.</summary>
    public string? CancelledInvoiceNo { get; set; }

    public DateTimeOffset? InvoiceCancelledAt { get; set; }

    public DateTimeOffset? InvoicedAt { get; set; }

    /// <summary>E-arşiv evrensel tekil numarası (UUID); sağlayıcıya gitmeden bir kez üretilir, yeniden denemede aynı kalır.</summary>
    public Guid? InvoiceEttn { get; set; }

    /// <summary>Sağlayıcının döndürdüğü fatura PDF adresi.</summary>
    public string? InvoicePdfUrl { get; set; }

    /// <summary>Son kesim denemesinin hatası; başarılı kesimde temizlenir.</summary>
    public string? InvoiceError { get; set; }

    public DateTimeOffset? InvoiceErrorAt { get; set; }

    /// <summary>Faturanın düzenlenme tarihi (manuel yüklemede kullanıcı girer).</summary>
    public DateOnly? InvoiceDate { get; set; }

    /// <summary>Yüklenen fatura PDF'inin rastgele erişim anahtarı; link bu anahtarla açılır.</summary>
    public string? InvoicePdfToken { get; set; }

    public Company Company { get; set; } = null!;

    public Warehouse Warehouse { get; set; } = null!;

    public Warehouse? TargetWarehouse { get; set; }

    public List<StockDocumentLine> Lines { get; private set; } = [];

    public List<StockDocumentPayment> Payments { get; private set; } = [];

    public static StockDocument CreateDraft(
        int companyId,
        StockDocumentType documentType,
        string documentNo,
        DateOnly documentDate,
        int warehouseId,
        string? description)
    {
        return new StockDocument
        {
            CompanyId = companyId,
            DocumentType = documentType,
            DocumentNo = documentNo,
            DocumentDate = documentDate,
            WarehouseId = warehouseId,
            Description = description,
            Status = DocumentStatus.Draft
        };
    }

    /// <summary>Mağaza satış tutarı (KDV dahil): satır miktar × fiyat toplamı.</summary>
    public decimal SalesTotal => Lines.Sum(line => decimal.Round(line.Quantity * line.UnitPrice, 2, MidpointRounding.AwayFromZero));

    public void AddLine(int stockCardId, decimal quantity, decimal unitCost, decimal unitPrice = 0, decimal channelDeduction = 0, decimal netProfit = 0, int? movementSign = null, string? note = null, bool isService = false, decimal vatRate = 0)
    {
        if (Status != DocumentStatus.Draft)
        {
            throw new DocumentPostingException("İşlenmiş belgeye satır eklenemez.");
        }

        if (quantity <= 0)
        {
            throw new DocumentPostingException("Miktar sıfırdan büyük olmalı.");
        }

        if (unitCost < 0)
        {
            throw new DocumentPostingException("Birim maliyet negatif olamaz.");
        }

        if (unitPrice < 0)
        {
            throw new DocumentPostingException("Satış fiyatı negatif olamaz.");
        }

        if (channelDeduction < 0)
        {
            throw new DocumentPostingException("Kanal kesintisi negatif olamaz.");
        }

        if (movementSign is int sign && sign is not (1 or -1))
        {
            throw new DocumentPostingException("Satır stok yönü giriş veya çıkış olmalı.");
        }

        if (isService && !DocumentPostingRules.AllowsServiceLines(DocumentType))
        {
            throw new DocumentPostingException("Hizmet kartı yalnız satış fişinde kullanılır.");
        }

        if (vatRate is < 0 or > 100)
        {
            throw new DocumentPostingException("KDV oranı 0 ile 100 arasında olmalı.");
        }

        var lineTotal = decimal.Round(quantity * unitPrice, 2, MidpointRounding.AwayFromZero);

        Lines.Add(new StockDocumentLine
        {
            StockCardId = stockCardId,
            Quantity = quantity,
            UnitCost = unitCost,
            UnitPrice = unitPrice,
            MovementSign = movementSign,
            ChannelDeductionSnapshot = channelDeduction,
            NetProfitSnapshot = netProfit,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            IsService = isService,
            VatRate = vatRate,
            VatAmount = vatRate == 0 ? 0 : decimal.Round(lineTotal * vatRate / (100 + vatRate), 2, MidpointRounding.AwayFromZero)
        });
    }

    /// <summary>Mağaza satış ödemesi: nakit kasaya, kart banka hesabına girer; veresiye müşteri carisinde açık kalır.</summary>
    public void AddSalePayment(PaymentMethod method, decimal amount, int? cashAccountId = null, int? bankAccountId = null)
    {
        if (DocumentType != StockDocumentType.StoreSale)
        {
            throw new DocumentPostingException("Satış ödemesi yalnız satış fişine eklenir.");
        }

        switch (method)
        {
            case PaymentMethod.Cash when cashAccountId is null || bankAccountId is not null:
                throw new DocumentPostingException("Nakit ödemede kasa seçilmeli.");
            case PaymentMethod.Card when bankAccountId is null || cashAccountId is not null:
                throw new DocumentPostingException("Kartlı ödemede banka hesabı seçilmeli.");
            case PaymentMethod.Credit when cashAccountId is not null || bankAccountId is not null:
                throw new DocumentPostingException("Veresiye ödemede kasa veya banka seçilmez.");
            case PaymentMethod.Transfer:
                throw new DocumentPostingException("Mağaza satışında ödeme nakit, kart veya veresiye olmalı.");
        }

        AddPayment(method, amount);
        Payments[^1].CashAccountId = cashAccountId;
        Payments[^1].BankAccountId = bankAccountId;
    }

    /// <summary>Satış fişinde ödemeler toplamı fiş tutarına eşit olmalı; veresiye müşteri ister.</summary>
    public void EnsureSalePayments()
    {
        if (Payments.Count == 0)
        {
            throw new DocumentPostingException("Satışta en az bir ödeme olmalı.");
        }

        var paid = Payments.Sum(payment => payment.Amount);
        if (paid != SalesTotal)
        {
            throw new DocumentPostingException($"Ödemeler toplamı ({paid:N2}) satış tutarına ({SalesTotal:N2}) eşit olmalı.");
        }

        if (Payments.Any(payment => payment.Method == PaymentMethod.Credit) && CustomerId is null)
        {
            throw new DocumentPostingException("Veresiye satışta müşteri seçilmeli.");
        }
    }

    public void AddPayment(PaymentMethod method, decimal amount)
    {
        if (Status != DocumentStatus.Draft)
        {
            throw new DocumentPostingException("İşlenmiş belgeye ödeme eklenemez.");
        }

        if (amount <= 0)
        {
            throw new DocumentPostingException("Ödeme tutarı sıfırdan büyük olmalı.");
        }

        Payments.Add(new StockDocumentPayment
        {
            Method = method,
            Amount = amount
        });
    }

    public DocumentPosting Post(PostingEffect effect, DateTimeOffset postedAt)
    {
        if (Status == DocumentStatus.Posted)
        {
            throw new DocumentPostingException("Belge zaten işlendi.");
        }

        if (Lines.Count == 0)
        {
            throw new DocumentPostingException("Satırsız belge işlenemez.");
        }

        if (effect.AffectsCurrentAccount)
        {
            throw new DocumentPostingException("Stok fişi cari hareketi üretmez. Cari etkisi fatura aggregate'inde yazılır.");
        }

        if (effect.AffectsStock && effect.StockSign is not (1 or -1))
        {
            throw new DocumentPostingException("Stok yönü giriş veya çıkış olmalı.");
        }

        if (DocumentType == StockDocumentType.StoreSale)
        {
            EnsureSalePayments();
        }

        Status = DocumentStatus.Posted;
        PostedAt = postedAt;

        // Hizmet satırı stok hareketi üretmez.
        var stockEntries = effect.AffectsStock
            ? Lines.Where(line => !line.IsService).Select(line => StockLedgerEntry.From(this, line, effect.StockSign)).ToList()
            : new List<StockLedgerEntry>();

        AddDomainEvent(new StockDocumentPostedEvent(this));

        return new DocumentPosting(stockEntries);
    }

    public DocumentPosting PostTransfer(DateTimeOffset postedAt)
    {
        if (Status == DocumentStatus.Posted)
        {
            throw new DocumentPostingException("Belge zaten işlendi.");
        }

        if (Lines.Count == 0)
        {
            throw new DocumentPostingException("Satırsız belge işlenemez.");
        }

        if (TargetWarehouseId is not int targetId || targetId == WarehouseId)
        {
            throw new DocumentPostingException("Hedef depo kaynak depodan farklı olmalı.");
        }

        Status = DocumentStatus.Posted;
        PostedAt = postedAt;

        var stockEntries = Lines
            .SelectMany(line => new[]
            {
                StockLedgerEntry.From(this, line, -1, WarehouseId),
                StockLedgerEntry.From(this, line, 1, targetId)
            })
            .ToList();

        AddDomainEvent(new StockDocumentPostedEvent(this));
        return new DocumentPosting(stockEntries);
    }

    public DocumentPosting PostCountDiff(DateTimeOffset postedAt)
    {
        if (Status == DocumentStatus.Posted)
        {
            throw new DocumentPostingException("Belge zaten işlendi.");
        }

        if (Lines.Count == 0)
        {
            throw new DocumentPostingException("Satırsız belge işlenemez.");
        }

        Status = DocumentStatus.Posted;
        PostedAt = postedAt;

        var stockEntries = Lines.Select(line =>
        {
            var sign = line.MovementSign ?? MovementSign;
            if (sign is not (1 or -1))
            {
                throw new DocumentPostingException("Sayım satırında stok yönü giriş veya çıkış olmalı.");
            }

            return StockLedgerEntry.From(this, line, sign.Value);
        }).ToList();

        AddDomainEvent(new StockDocumentPostedEvent(this));
        return new DocumentPosting(stockEntries);
    }
}
