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

    /// <summary>Belge oluşurken cari kartın birincil adresinden kopyalanır.</summary>
    public string? PartyAddressText { get; set; }

    public DocumentStatus Status { get; private set; } = DocumentStatus.Draft;

    public DateTimeOffset? PostedAt { get; private set; }

    public bool IsInvoiced { get; set; }

    public string? InvoiceNo { get; set; }

    public EArchiveProvider? EArchiveProvider { get; set; }

    public DateTimeOffset? InvoicedAt { get; set; }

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

    public void AddLine(int stockCardId, decimal quantity, decimal unitCost, decimal unitPrice = 0, decimal channelDeduction = 0, decimal netProfit = 0, int? movementSign = null, string? note = null)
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

        Lines.Add(new StockDocumentLine
        {
            StockCardId = stockCardId,
            Quantity = quantity,
            UnitCost = unitCost,
            UnitPrice = unitPrice,
            MovementSign = movementSign,
            ChannelDeductionSnapshot = channelDeduction,
            NetProfitSnapshot = netProfit,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim()
        });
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

        Status = DocumentStatus.Posted;
        PostedAt = postedAt;

        var stockEntries = effect.AffectsStock
            ? Lines.Select(line => StockLedgerEntry.From(this, line, effect.StockSign)).ToList()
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
