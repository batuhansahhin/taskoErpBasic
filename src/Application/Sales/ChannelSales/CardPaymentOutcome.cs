using Tasko.Application.Common.Interfaces;
using Tasko.Application.Parties;
using Tasko.Application.Finance.FinanceDocuments;
using Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.ChannelSales;

/// <summary>
/// Kart ödeme sonucunu uygular (demo dönüşü, PayTR bildirimi ve zaman aşımı aynı yolu kullanır):
/// başarılıysa sipariş ödenir ve satış + tahsilat işlenir; başarısızsa sipariş iptal edilir, stok ve kupon geri döner.
/// </summary>
public class CardPaymentOutcome
{
    private readonly IApplicationDbContext _context;
    private readonly IPartyLedgerService _ledger;
    private readonly IFinancePostingService _financePosting;
    private readonly IMarketplaceOrderIngestion _ingest;
    private readonly TimeProvider _time;

    public CardPaymentOutcome(
        IApplicationDbContext context,
        IPartyLedgerService ledger,
        IFinancePostingService financePosting,
        IMarketplaceOrderIngestion ingest,
        TimeProvider time)
    {
        _context = context;
        _ledger = ledger;
        _financePosting = financePosting;
        _ingest = ingest;
        _time = time;
    }

    public async Task ApplyAsync(MarketplaceOrder order, bool success, CancellationToken cancellationToken)
    {
        if (order.PaymentStatus is PaymentStatus.Paid or PaymentStatus.Failed)
        {
            return;
        }

        await _context.ExecuteInTransactionAsync(async token =>
        {
            if (success)
            {
                order.PaymentStatus = PaymentStatus.Paid;
                await ChannelSalePosting.RecordAsync(_context, _ledger, _financePosting, order, collect: true, _time.GetUtcNow(), token);
                await _context.SaveChangesAsync(token);
                return;
            }

            order.PaymentStatus = PaymentStatus.Failed;
            if (!string.IsNullOrEmpty(order.CouponCode) && order.Status != MarketplaceOrderStatus.Cancelled)
            {
                var coupon = await _context.B2CCoupons
                    .SingleOrDefaultAsync(item => item.CompanyId == order.CompanyId && item.Code == order.CouponCode, token);
                if (coupon is { UsedCount: > 0 })
                {
                    coupon.UsedCount -= 1;
                }
            }

            await _context.SaveChangesAsync(token);
            if (order.Status != MarketplaceOrderStatus.Cancelled)
            {
                await ChannelSalePosting.CancelUnpaidAsync(_ingest, order, token);
            }
        }, cancellationToken);
    }
}
