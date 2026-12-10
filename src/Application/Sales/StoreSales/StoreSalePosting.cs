using Tasko.Application.Common.Interfaces;
using Tasko.Application.Finance.FinanceDocuments;
using Tasko.Application.Inventory;
using Tasko.Application.Parties;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Exceptions;
using Tasko.Domain.Finance;
using Tasko.Domain.Sales;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.StoreSales;

/// <summary>
/// Satış fişini tek çekirdeğe işler: stok düşer (hizmet satırı hariç), müşteri carisine satış borcu yazılır,
/// nakit ve kart ödemeleri otomatik tahsilat fişiyle (kasa: Tahsilat Makbuzu, banka: Gelen Havale) kapanır.
/// Veresiye kısım cari bakiyede açık kalır. Değişiklikleri çağıran kaydeder; çağıran transaction açar.
/// </summary>
internal static class StoreSalePosting
{
    public static async Task PostAsync(
        IApplicationDbContext context,
        IStockPostingService stockPosting,
        IPartyLedgerService ledger,
        IFinancePostingService financePosting,
        StockDocument sale,
        CancellationToken cancellationToken)
    {
        if (sale.Status == DocumentStatus.Posted)
        {
            throw new ValidationException([new ValidationFailure(nameof(sale.Status), "Satış zaten işlendi.")]);
        }

        if (sale.CustomerId is not int customerId)
        {
            throw new ValidationException([new ValidationFailure(nameof(sale.CustomerId), "Satışta müşteri yok.")]);
        }

        await StoreSaleCosts.RefreshAsync(context, sale, cancellationToken);
        StoreSaleCosts.SnapshotProfit(sale);
        try
        {
            await stockPosting.PostAsync(sale, cancellationToken);
        }
        catch (DocumentPostingException ex)
        {
            throw new ValidationException([new ValidationFailure("Lines", ex.Message)]);
        }

        var total = sale.SalesTotal;
        ledger.RecordCustomer(sale.CompanyId, customerId, CustomerLedgerEntryType.CreditSale, sale.DocumentDate, total,
            new PartyLedgerReference(sale.DocumentNo, sale.Id, Note: "Mağaza satışı"));

        var groups = sale.Payments
            .Where(payment => payment.Method is PaymentMethod.Cash or PaymentMethod.Card)
            .GroupBy(payment => (payment.Method, payment.CashAccountId, payment.BankAccountId));
        foreach (var group in groups)
        {
            var amount = group.Sum(payment => payment.Amount);
            var (method, cashId, bankId) = group.Key;
            var type = method == PaymentMethod.Cash ? FinanceDocumentType.Collection : FinanceDocumentType.IncomingTransfer;
            var collection = await QuickFinanceDocument.CreateAndPostAsync(
                context,
                financePosting,
                sale.CompanyId,
                type,
                sale.DocumentDate,
                $"{sale.DocumentNo} mağaza satışı tahsilatı",
                [
                    QuickFinanceDocument.Header(cashId, bankId, FinancePostingRules.For(type).HeaderSide!.Value, amount),
                    new FinanceDocumentLineInput
                    {
                        AccountKind = FinanceAccountKind.Customer,
                        AccountId = customerId,
                        Side = FinanceSide.Credit,
                        Amount = amount,
                        Note = sale.DocumentNo
                    }
                ],
                method,
                cancellationToken);
            collection.SourceStockDocumentId = sale.Id;
        }
    }
}

/// <summary>Satış satırının birim maliyeti: depodaki ortalama maliyet, yoksa kartın alış fiyatı. Hizmet satırı maliyetsizdir.</summary>
internal static class StoreSaleCosts
{
    public static async Task RefreshAsync(IApplicationDbContext context, StockDocument sale, CancellationToken cancellationToken)
    {
        var cardIds = sale.Lines.Where(line => !line.IsService).Select(line => line.StockCardId).Distinct().ToList();
        if (cardIds.Count == 0)
        {
            return;
        }

        var averages = await context.StockBalances.AsNoTracking()
            .Where(balance => balance.CompanyId == sale.CompanyId && balance.WarehouseId == sale.WarehouseId && cardIds.Contains(balance.StockCardId))
            .Select(balance => new { balance.StockCardId, balance.AverageUnitCost })
            .ToListAsync(cancellationToken);
        var purchase = await context.StockCards.AsNoTracking()
            .Where(card => cardIds.Contains(card.Id))
            .Select(card => new { card.Id, card.PurchasePrice })
            .ToListAsync(cancellationToken);

        foreach (var line in sale.Lines.Where(line => !line.IsService))
        {
            var average = averages.FirstOrDefault(item => item.StockCardId == line.StockCardId)?.AverageUnitCost ?? 0;
            line.UnitCost = average > 0 ? average : purchase.FirstOrDefault(item => item.Id == line.StockCardId)?.PurchasePrice ?? 0;
        }
    }

    /// <summary>
    /// Satır net kârı, pazaryeriyle aynı formülle ve kanal kesintisi sıfırken: satış − maliyet − ödenecek net KDV.
    /// Satış raporu bu anlık kopyayı okur; sonradan değişen maliyet geçmiş satışı değiştirmez.
    /// </summary>
    public static void SnapshotProfit(StockDocument sale)
    {
        foreach (var line in sale.Lines)
        {
            var unit = NetProfitCalculator.Calculate(new NetProfitRequest(
                SalePrice: line.UnitPrice,
                UnitCost: line.IsService ? 0 : line.UnitCost,
                VatRate: line.VatRate,
                CommissionRate: 0, OutgoingShippingCost: 0, ReturnShippingCost: 0, ExtraLogisticsFee: 0,
                PackagingCost: 0, PlatformServiceFee: 0, WithholdingTaxRate: 0, AdCostRate: 0,
                EstimatedReturnRate: 0, DamageLossRate: 0));
            line.ChannelDeductionSnapshot = 0;
            line.NetProfitSnapshot = unit.ForQuantity(line.Quantity).NetProfit;
        }
    }
}
