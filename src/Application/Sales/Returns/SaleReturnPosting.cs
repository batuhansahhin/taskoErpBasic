using Tasko.Application.Common.Interfaces;
using Tasko.Application.Finance.FinanceDocuments;
using Tasko.Application.Inventory;
using Tasko.Application.Inventory.StockEntries;
using Tasko.Application.Parties;
using Tasko.Application.Parties.Customers;
using Tasko.Application.Sales.ChannelSales;
using Tasko.Application.Sales.Marketplace;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Exceptions;
using Tasko.Domain.Finance;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Returns;

/// <summary>İade edilecek kart ve miktar.</summary>
public record SaleReturnLineInput
{
    public int StockCardId { get; init; }

    public decimal Quantity { get; init; }
}

/// <summary>Satış belgesinde bir kartın satılan, önceden iade edilen ve kalan miktarı (birim tutarlar ortalamadır).</summary>
internal sealed record ReturnableLine(
    int StockCardId,
    string Code,
    string Name,
    bool IsService,
    decimal Sold,
    decimal Returned,
    decimal UnitPrice,
    decimal UnitCost,
    decimal VatRate)
{
    public decimal Remaining => Sold - Returned;
}

/// <summary>
/// İadenin bağlandığı satış: müşteri, müşteriye yazılan satış tutarı ve satır bazında kalan miktar.
/// <see cref="ChargedTotal"/> cariye yazılan tutardır (pazaryeri ve vitrinde kargo ve indirim dahil).
/// </summary>
internal sealed record SaleReturnSource(
    StockDocument Sale,
    MarketplaceOrder? Order,
    int? CustomerId,
    decimal ChargedTotal,
    decimal GrossTotal,
    decimal CreditedSoFar,
    IReadOnlyList<ReturnableLine> Lines)
{
    /// <summary>Satır fiyatını cariye yazılan tutara ölçekler (kargo ve indirim satırlara oransal dağılır).</summary>
    public decimal PriceFactor => GrossTotal > 0 && ChargedTotal > 0 ? ChargedTotal / GrossTotal : 1m;

    public bool FullyReturned => Lines.All(line => line.Remaining <= 0);
}

public sealed record SaleReturnPosted(StockDocument Document, decimal Credit, decimal CommissionRefund);

/// <summary>
/// Sprint 9.1: satıştan iade. Mağaza, vitrin ve pazaryeri satışının iadesi tek <see cref="StockDocumentType.ReturnIn"/>
/// fişidir ve satış belgesine (<see cref="StockDocument.SourceDocumentId"/>) bağlanır. Miktar satılandan önceki iadeler
/// düşülerek sınırlanır; tutar satışın müşterisine iade alacağı olarak yazılır. Pazaryeri iadesinde 8.3'te düşülen
/// kesinti aynı oranda masraf iadesiyle geri yazılır. Hasarlı iade stoğa girip aynı anda fire çıkışıyla düşer.
/// Değişiklikleri çağıran kaydeder ve transaction'ı çağıran açar.
/// </summary>
internal static class SaleReturnPosting
{
    public static bool IsReturnableType(StockDocumentType type) =>
        type is StockDocumentType.StoreSale or StockDocumentType.MarketplaceSale;

    public static async Task<SaleReturnSource> LoadAsync(
        IApplicationDbContext context,
        int companyId,
        int saleDocumentId,
        CancellationToken cancellationToken)
    {
        var sale = await context.StockDocuments
            .Include(document => document.Lines)
            .ThenInclude(line => line.StockCard)
            .SingleOrDefaultAsync(document => document.Id == saleDocumentId && document.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(saleDocumentId, sale);
        if (!IsReturnableType(sale.DocumentType) || sale.Status != DocumentStatus.Posted)
        {
            throw Invalid(nameof(saleDocumentId), "İade yalnız işlenmiş mağaza, vitrin veya pazaryeri satışına bağlanır.");
        }

        MarketplaceOrder? order = null;
        int? customerId = sale.CustomerId;
        var charged = sale.SalesTotal;
        if (sale.DocumentType == StockDocumentType.MarketplaceSale)
        {
            order = await context.MarketplaceOrders
                .Include(item => item.Lines)
                .SingleOrDefaultAsync(item => item.StockDocumentId == sale.Id, cancellationToken);
            if (order?.SaleRecordedAt is null)
            {
                // Satış cariye yazılmadıysa iade de cariye yazılmaz; yalnız stok döner.
                customerId = null;
                charged = 0;
            }
            else
            {
                customerId = (await ChannelSalePosting.SaleCustomerAsync(context, order, cancellationToken)).Id;
                charged = ChannelSalePosting.Total(order);
            }
        }

        // SQLite decimal toplamı sunucuda yapamaz; iade satırları bellekte toplanır.
        var returnedLines = await context.StockDocumentLines.AsNoTracking()
            .Where(line => line.StockDocument.SourceDocumentId == sale.Id
                && line.StockDocument.DocumentType == StockDocumentType.ReturnIn
                && line.StockDocument.Status == DocumentStatus.Posted)
            .Select(line => new { line.StockCardId, line.Quantity, line.UnitPrice })
            .ToListAsync(cancellationToken);
        var returned = returnedLines
            .GroupBy(line => line.StockCardId)
            .ToDictionary(group => group.Key, group => group.Sum(line => line.Quantity));
        var credited = returnedLines.Sum(line => decimal.Round(line.Quantity * line.UnitPrice, 2, MidpointRounding.AwayFromZero));

        var lines = sale.Lines
            .GroupBy(line => line.StockCardId)
            .Select(group =>
            {
                var sold = group.Sum(line => line.Quantity);
                var first = group.First();
                return new ReturnableLine(
                    group.Key,
                    first.StockCard.Code,
                    first.StockCard.Name,
                    first.IsService,
                    sold,
                    returned.GetValueOrDefault(group.Key),
                    sold == 0 ? 0 : group.Sum(line => line.Quantity * line.UnitPrice) / sold,
                    sold == 0 ? 0 : group.Sum(line => line.Quantity * line.UnitCost) / sold,
                    first.VatRate);
            })
            .ToList();

        var gross = sale.Lines.Sum(line => line.Quantity * line.UnitPrice);
        return new SaleReturnSource(sale, order, customerId, charged, gross, credited, lines);
    }

    public static async Task<SaleReturnPosted> PostAsync(
        IApplicationDbContext context,
        IStockPostingService stockPosting,
        IPartyLedgerService ledger,
        IFinancePostingService financePosting,
        SaleReturnSource source,
        IReadOnlyList<SaleReturnLineInput> requested,
        int warehouseId,
        bool isDamaged,
        DateOnly date,
        string? note,
        CancellationToken cancellationToken)
    {
        var sale = source.Sale;
        var picked = requested
            .Where(line => line.Quantity > 0)
            .GroupBy(line => line.StockCardId)
            .Select(group => (Line: source.Lines.SingleOrDefault(item => item.StockCardId == group.Key), Quantity: group.Sum(item => item.Quantity), group.Key))
            .ToList();
        if (picked.Count == 0)
        {
            throw Invalid("Lines", "İade edilecek satır seçin.");
        }

        foreach (var (line, quantity, cardId) in picked)
        {
            if (line is null)
            {
                throw Invalid("Lines", $"Kart {cardId} bu satışta yok.");
            }

            if (quantity > line.Remaining)
            {
                throw Invalid("Lines", $"{line.Code} için en fazla {line.Remaining:0.####} iade alınabilir.");
            }
        }

        var factor = source.PriceFactor;
        var documentNo = await DocumentNumbers.NextAsync(context, sale.CompanyId, StockDocumentType.ReturnIn, cancellationToken);
        var document = StockDocument.CreateDraft(
            sale.CompanyId,
            StockDocumentType.ReturnIn,
            documentNo,
            date,
            warehouseId,
            string.IsNullOrWhiteSpace(note) ? $"{sale.DocumentNo} satış iadesi" : note.Trim());
        document.SourceDocumentId = sale.Id;
        document.CustomerId = source.CustomerId;
        foreach (var (line, quantity, _) in picked)
        {
            document.AddLine(
                line!.StockCardId,
                quantity,
                line.UnitCost,
                decimal.Round(line.UnitPrice * factor, 4, MidpointRounding.AwayFromZero),
                isService: line.IsService,
                vatRate: line.VatRate);
        }

        var completes = source.Lines.All(line =>
            line.Remaining - picked.Where(item => item.Key == line.StockCardId).Sum(item => item.Quantity) <= 0);
        var credit = source.CustomerId is null
            ? 0m
            : completes
                ? Math.Max(0m, source.ChargedTotal - source.CreditedSoFar)
                : document.SalesTotal;

        context.StockDocuments.Add(document);
        await context.SaveChangesAsync(cancellationToken);
        await PostStockAsync(stockPosting, document, cancellationToken);
        if (source.CustomerId is int customerId && credit > 0)
        {
            ledger.RecordCustomer(sale.CompanyId, customerId, CustomerLedgerEntryType.ReturnCredit, date, credit,
                new PartyLedgerReference(document.DocumentNo, document.Id, Note: $"{sale.DocumentNo} satış iadesi"));
        }

        if (isDamaged)
        {
            await WriteOffAsync(context, stockPosting, sale, document, warehouseId, date, cancellationToken);
        }

        var refund = await RefundCommissionAsync(context, financePosting, source, document, completes, date, cancellationToken);
        return new SaleReturnPosted(document, credit, refund);
    }

    /// <summary>Hasarlı iade satılamaz: iade girişiyle aynı maliyetten fire çıkışı yazılır.</summary>
    private static async Task WriteOffAsync(
        IApplicationDbContext context,
        IStockPostingService stockPosting,
        StockDocument sale,
        StockDocument returned,
        int warehouseId,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var stockLines = returned.Lines.Where(line => !line.IsService).ToList();
        if (stockLines.Count == 0)
        {
            return;
        }

        var number = await DocumentNumbers.NextAsync(context, sale.CompanyId, StockDocumentType.WasteOut, cancellationToken);
        var waste = StockDocument.CreateDraft(sale.CompanyId, StockDocumentType.WasteOut, number, date, warehouseId,
            $"Hasarlı iade {returned.DocumentNo}");
        waste.SourceDocumentId = sale.Id;
        foreach (var line in stockLines)
        {
            waste.AddLine(line.StockCardId, line.Quantity, line.UnitCost);
        }

        context.StockDocuments.Add(waste);
        await context.SaveChangesAsync(cancellationToken);
        await PostStockAsync(stockPosting, waste, cancellationToken);
    }

    /// <summary>
    /// Pazaryeri iadesinde düşülen kesintinin iade edilen tutar oranındaki kısmı pazaryeri carisine geri yazılır.
    /// Son iadede kalan kesintinin tamamı geri döner.
    /// </summary>
    private static async Task<decimal> RefundCommissionAsync(
        IApplicationDbContext context,
        IFinancePostingService financePosting,
        SaleReturnSource source,
        StockDocument returned,
        bool completes,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        if (source.Order is not { } order || !MarketplaceCustomer.IsMarketplace(order.Channel) || source.CustomerId is not int customerId)
        {
            return 0;
        }

        var saleId = source.Sale.Id;
        var postedLines = await context.FinanceDocumentLines.AsNoTracking()
            .Where(line => line.AccountKind == FinanceAccountKind.Expense
                && line.FinanceDocument.SourceStockDocumentId == saleId
                && line.FinanceDocument.Status == DocumentStatus.Posted
                && (line.FinanceDocument.DocumentType == FinanceDocumentType.Expense
                    || line.FinanceDocument.DocumentType == FinanceDocumentType.ExpenseRefund))
            .Select(line => new { line.FinanceDocument.DocumentType, line.Debit, line.Credit })
            .ToListAsync(cancellationToken);
        var deducted = postedLines.Where(line => line.DocumentType == FinanceDocumentType.Expense).Sum(line => line.Debit);
        var refunded = postedLines.Where(line => line.DocumentType == FinanceDocumentType.ExpenseRefund).Sum(line => line.Credit);
        var open = deducted - refunded;
        if (open <= 0)
        {
            return 0;
        }

        var returnedGross = returned.Lines.Sum(line => line.Quantity * line.UnitPrice) / source.PriceFactor;
        var refund = completes || source.GrossTotal <= 0
            ? open
            : Math.Min(open, decimal.Round(deducted * returnedGross / source.GrossTotal, 2, MidpointRounding.AwayFromZero));
        if (refund <= 0)
        {
            return 0;
        }

        var expense = await MarketplaceSettlement.EnsureExpenseCardAsync(context, order.CompanyId, cancellationToken);
        if (expense.Id == 0)
        {
            await context.SaveChangesAsync(cancellationToken);
        }

        var name = MarketplaceCustomer.NameFor(order.Channel);
        var document = await QuickFinanceDocument.CreateAndPostAsync(
            context,
            financePosting,
            order.CompanyId,
            FinanceDocumentType.ExpenseRefund,
            date,
            $"{name} siparişi {order.OrderNumber} iade kesinti geri dönüşü ({returned.DocumentNo})",
            [
                new FinanceDocumentLineInput
                {
                    AccountKind = FinanceAccountKind.Customer,
                    AccountId = customerId,
                    Side = FinanceSide.Debit,
                    Amount = refund,
                    IsHeader = true,
                    Note = order.OrderNumber
                },
                new FinanceDocumentLineInput
                {
                    AccountKind = FinanceAccountKind.Expense,
                    AccountId = expense.Id,
                    Side = FinanceSide.Credit,
                    Amount = refund,
                    VatRate = 0m,
                    Note = $"{name} iade edilen siparişin kesintisi"
                }
            ],
            paymentMethod: null,
            cancellationToken);
        document.SourceStockDocumentId = saleId;
        return refund;
    }

    private static async Task PostStockAsync(IStockPostingService stockPosting, StockDocument document, CancellationToken cancellationToken)
    {
        try
        {
            await stockPosting.PostAsync(document, cancellationToken);
        }
        catch (DocumentPostingException ex)
        {
            throw Invalid("Lines", ex.Message);
        }
    }

    private static ValidationException Invalid(string property, string message) =>
        new([new ValidationFailure(property, message)]);
}
