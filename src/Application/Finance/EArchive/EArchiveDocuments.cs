using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Finance.EArchive;

/// <summary>
/// Sprint 9.2: e-arşiv havuzunun belge kuralı. Faturalanır: işlenmiş mağaza satışı; kargolanmış ve iptal edilmemiş
/// pazaryeri veya vitrin satışı; faturası kesilmiş satışa bağlı işlenmiş iade fişi (iade faturası, satış faturasına
/// atıfla). Bir belgenin tek geçerli faturası olur; iptal edilen fatura belgeyi havuza geri bırakır.
/// </summary>
internal static class EArchiveDocuments
{
    public static readonly StockDocumentType[] Types =
        [StockDocumentType.StoreSale, StockDocumentType.MarketplaceSale, StockDocumentType.ReturnIn];

    /// <summary>Faturalanabilir belgeler (henüz faturalanmamış olanlar dahil, faturalanmış olanlar dahil).</summary>
    public static IQueryable<StockDocument> Eligible(IApplicationDbContext context, int companyId) =>
        context.StockDocuments.Where(document => document.CompanyId == companyId
            && document.Status == DocumentStatus.Posted
            && (document.DocumentType == StockDocumentType.StoreSale
                || (document.DocumentType == StockDocumentType.MarketplaceSale
                    && context.MarketplaceOrders.Any(order => order.StockDocumentId == document.Id
                        && (order.Status == MarketplaceOrderStatus.Shipped || (document.IsInvoiced && order.Status == MarketplaceOrderStatus.Cancelled))))
                || (document.DocumentType == StockDocumentType.ReturnIn
                    && document.SourceDocumentId != null
                    && context.StockDocuments.Any(source => source.Id == document.SourceDocumentId && source.IsInvoiced))));

    /// <summary>Faturadaki alıcı adı: pazaryeri/vitrin siparişinde sipariş müşterisi, mağazada cari kart.</summary>
    public static async Task<string> CustomerNameAsync(IApplicationDbContext context, StockDocument document, CancellationToken cancellationToken)
    {
        var saleId = document.DocumentType == StockDocumentType.ReturnIn ? document.SourceDocumentId ?? document.Id : document.Id;
        var orderCustomer = await context.MarketplaceOrders.AsNoTracking()
            .Where(order => order.StockDocumentId == saleId)
            .Select(order => order.CustomerName)
            .FirstOrDefaultAsync(cancellationToken);
        if (!string.IsNullOrWhiteSpace(orderCustomer))
        {
            return orderCustomer;
        }

        var customer = document.CustomerId is int customerId
            ? await context.Customers.AsNoTracking().Where(item => item.Id == customerId).Select(item => item.Name).FirstOrDefaultAsync(cancellationToken)
            : null;
        return string.IsNullOrWhiteSpace(customer) ? "Perakende" : customer;
    }

    public static string Channel(StockDocumentType type, SalesChannel? channel) => type switch
    {
        StockDocumentType.StoreSale => "Mağaza",
        StockDocumentType.ReturnIn => "İade",
        _ => channel switch
        {
            SalesChannel.B2C => "Vitrin",
            SalesChannel.Trendyol => "Trendyol",
            SalesChannel.Hepsiburada => "Hepsiburada",
            SalesChannel.Ciceksepeti => "Çiçeksepeti",
            _ => "Pazaryeri"
        }
    };

    public static async Task<EArchiveConnection?> ConnectionAsync(
        IApplicationDbContext context,
        ISecretProtector secrets,
        int companyId,
        EArchiveProvider provider,
        CancellationToken cancellationToken)
    {
        var credential = await context.EArchiveCredentials.AsNoTracking()
            .SingleOrDefaultAsync(item => item.CompanyId == companyId && item.Provider == provider, cancellationToken);
        return credential is null
            ? null
            : new EArchiveConnection(
                credential.BaseUrl,
                secrets.Unprotect(credential.ApiKey),
                secrets.Unprotect(credential.ApiSecret),
                credential.CompanyOrSupplierId);
    }
}
