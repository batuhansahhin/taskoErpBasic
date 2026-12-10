using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.ChannelSales;

/// <summary>
/// Süresinde tamamlanmayan kart ödemesi başarısız sayılır: sipariş iptal edilir, stok iade girişiyle ve kupon geri döner.
/// Arka plan işi her dakika <see cref="Timeout"/> öncesini tarar; kullanıcı isteği değildir (rol gerekmez).
/// </summary>
public class CardPaymentExpiry
{
    public static readonly TimeSpan Timeout = TimeSpan.FromMinutes(30);

    private readonly IApplicationDbContext _context;
    private readonly CardPaymentOutcome _outcome;

    public CardPaymentExpiry(IApplicationDbContext context, CardPaymentOutcome outcome)
    {
        _context = context;
        _outcome = outcome;
    }

    /// <summary><paramref name="createdBefore"/> öncesinde açılmış, hâlâ bekleyen kart ödemelerini kapatır; kapatılan sipariş sayısını döner.</summary>
    public async Task<int> ExpireAsync(DateTimeOffset createdBefore, CancellationToken cancellationToken)
    {
        // Bekleyen kart siparişi az olur; tarih filtresi SQLite uyumu için bellekte uygulanır.
        var pending = await _context.MarketplaceOrders
            .Include(order => order.Lines)
            .Where(order => order.Channel == SalesChannel.B2C
                && order.PaymentMethod == ChannelSalePosting.CardPayment
                && order.PaymentStatus == PaymentStatus.Pending)
            .ToListAsync(cancellationToken);

        var expired = 0;
        foreach (var order in pending.Where(order => order.Created < createdBefore))
        {
            await _outcome.ApplyAsync(order, success: false, cancellationToken);
            expired++;
        }

        return expired;
    }
}
