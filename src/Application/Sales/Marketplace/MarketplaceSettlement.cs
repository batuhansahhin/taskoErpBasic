using Tasko.Application.Common.Interfaces;
using Tasko.Application.Finance.FinanceDocuments;
using Tasko.Application.Parties.Customers;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Finance;

namespace Tasko.Application.Sales.Marketplace;

/// <summary>
/// Sprint 8.3: kargolanan pazaryeri siparişinde pazaryerinin kestiği tutar (komisyon, kargo, hizmet bedeli, stopaj)
/// tek masraf fişiyle "Pazaryeri Kesintileri" masraf kartına yazılır ve pazaryeri carisinden düşülür. Böylece cari
/// bakiyesi beklenen hakedişe (satış − kesinti) eşit olur; hakediş gelince Finans Fişleri'nden Gelen Havale girilir.
/// Değişiklikleri çağıran kaydeder.
/// </summary>
internal static class MarketplaceSettlement
{
    public const string ExpenseCardCode = "PZR-KESINTI";
    public const string ExpenseCardName = "Pazaryeri Kesintileri";

    public static decimal Deduction(MarketplaceOrder order) =>
        decimal.Round(order.Lines.Sum(line => line.SettlementDeduction), 2, MidpointRounding.AwayFromZero);

    public static async Task PostDeductionAsync(
        IApplicationDbContext context,
        IFinancePostingService financePosting,
        MarketplaceOrder order,
        StockDocument document,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (!MarketplaceCustomer.IsMarketplace(order.Channel))
        {
            return;
        }

        var deduction = Deduction(order);
        if (deduction <= 0)
        {
            return;
        }

        var customer = await MarketplaceCustomer.EnsureAsync(context, order.CompanyId, order.Channel, cancellationToken);
        var expense = await EnsureExpenseCardAsync(context, order.CompanyId, cancellationToken);
        if (customer.Id == 0 || expense.Id == 0)
        {
            await context.SaveChangesAsync(cancellationToken);
        }

        var name = MarketplaceCustomer.NameFor(order.Channel);
        var posted = await QuickFinanceDocument.CreateAndPostAsync(
            context,
            financePosting,
            order.CompanyId,
            FinanceDocumentType.Expense,
            DateOnly.FromDateTime(now.LocalDateTime),
            $"{name} siparişi {order.OrderNumber} kesintisi",
            [
                new FinanceDocumentLineInput
                {
                    AccountKind = FinanceAccountKind.Customer,
                    AccountId = customer.Id,
                    Side = FinanceSide.Credit,
                    Amount = deduction,
                    IsHeader = true,
                    Note = order.OrderNumber
                },
                new FinanceDocumentLineInput
                {
                    AccountKind = FinanceAccountKind.Expense,
                    AccountId = expense.Id,
                    Side = FinanceSide.Debit,
                    Amount = deduction,
                    // Kesinti tutarı pazaryerinin faturaladığı brüt tutardır; KDV ayrıştırılmaz.
                    VatRate = 0m,
                    Note = $"{name} komisyon, kargo, hizmet bedeli ve stopaj"
                }
            ],
            paymentMethod: null,
            cancellationToken);
        posted.SourceStockDocumentId = document.Id;
    }

    /// <summary>Firma başına tek "Pazaryeri Kesintileri" masraf kartı; yoksa ekler (kaydetmez).</summary>
    public static async Task<ExpenseCard> EnsureExpenseCardAsync(IApplicationDbContext context, int companyId, CancellationToken cancellationToken)
    {
        var existing = context.ExpenseCards.Local.SingleOrDefault(card => card.CompanyId == companyId && card.Code == ExpenseCardCode)
            ?? await context.ExpenseCards.SingleOrDefaultAsync(card => card.CompanyId == companyId && card.Code == ExpenseCardCode, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var card = new ExpenseCard
        {
            CompanyId = companyId,
            Code = ExpenseCardCode,
            Name = ExpenseCardName,
            PurchaseVatRate = 0m,
            Description = "Sistem kartı: pazaryerinin hakedişten kestiği komisyon, kargo, hizmet bedeli ve stopaj."
        };
        context.ExpenseCards.Add(card);
        return card;
    }
}
