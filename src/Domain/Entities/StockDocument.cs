using ErpLite.Domain.Inventory;

namespace ErpLite.Domain.Entities;

public class StockDocument : BaseAuditableEntity
{
    public int CompanyId { get; set; }

    public StockDocumentType DocumentType { get; set; }

    public string DocumentNo { get; set; } = string.Empty;

    public DateOnly DocumentDate { get; set; }

    public int WarehouseId { get; set; }

    public string? Description { get; set; }

    public DocumentStatus Status { get; private set; } = DocumentStatus.Draft;

    public DateTimeOffset? PostedAt { get; private set; }

    public Company Company { get; set; } = null!;

    public Warehouse Warehouse { get; set; } = null!;

    public List<StockDocumentLine> Lines { get; private set; } = [];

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

    public void AddLine(int stockCardId, decimal quantity, decimal unitCost)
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

        Lines.Add(new StockDocumentLine
        {
            StockCardId = stockCardId,
            Quantity = quantity,
            UnitCost = unitCost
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

        Status = DocumentStatus.Posted;
        PostedAt = postedAt;

        var stockEntries = effect.AffectsStock
            ? Lines.Select(line => StockLedgerEntry.From(this, line, effect.StockSign)).ToList()
            : new List<StockLedgerEntry>();

        AddDomainEvent(new StockDocumentPostedEvent(this));

        return new DocumentPosting(stockEntries, []);
    }
}
