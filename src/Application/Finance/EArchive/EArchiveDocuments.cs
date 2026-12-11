using Tasko.Application.Common.Interfaces;
using Tasko.Application.Sales.ChannelSales;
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

    public const string UnverifiedProvider = "Bu sağlayıcı henüz doğrulanmadı. Faturayı entegratör portalınızda kesip PDF'ini yükleyin.";

    /// <summary>Fatura kesme süresi (VUK 231/5): teslimden (belgenin işlendiği gün) itibaren 7 gün.</summary>
    public const int InvoiceDueDays = 7;

    private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

    /// <summary>Türkiye günü (UTC+3).</summary>
    public static DateOnly TurkeyDate(DateTimeOffset value) => DateOnly.FromDateTime(value.ToOffset(TurkeyOffset).DateTime);

    /// <summary>Teslim günü: işlenme anı (pazaryeri/vitrin satışında sevk anı), yoksa belge tarihi.</summary>
    public static DateOnly DeliveryDate(DateTimeOffset? postedAt, DateOnly documentDate) =>
        postedAt is { } posted ? TurkeyDate(posted) : documentDate;

    /// <summary>Yalnız 10 haneli VKN veya 11 haneli TCKN kabul edilir; diğer her değer nihai tüketici numarasına düşer.</summary>
    public static string ReceiverTaxNumber(params string?[] candidates)
    {
        foreach (var candidate in candidates)
        {
            var value = candidate?.Trim();
            if (value is { Length: 10 or 11 } && value.All(char.IsAsciiDigit))
            {
                return value;
            }
        }

        return EArchiveInternetSale.FinalConsumerTaxNumber;
    }

    public static bool IsTaxNumber(string? value) => value is { Length: 10 or 11 } && value.All(char.IsAsciiDigit);

    /// <summary>
    /// Faturanın alıcı numarasını ve internet satışı bilgilerini çıkarır. Eksik zorunlu bilgi (vitrin adresi,
    /// taşıyıcı VKN'si) <c>Error</c> olarak döner; fatura kesilmez.
    /// </summary>
    public static async Task<(string ReceiverTaxNumber, EArchiveInternetSale? InternetSale, string? Error)> InvoiceDetailsAsync(
        IApplicationDbContext context,
        int companyId,
        StockDocument document,
        CancellationToken cancellationToken)
    {
        var saleId = document.DocumentType == StockDocumentType.ReturnIn ? document.SourceDocumentId ?? document.Id : document.Id;
        var order = await context.MarketplaceOrders.AsNoTracking()
            .Include(item => item.Carrier)
            .FirstOrDefaultAsync(item => item.StockDocumentId == saleId, cancellationToken);
        var customerTaxNumber = document.CustomerId is int customerId
            ? await context.Customers.AsNoTracking().Where(item => item.Id == customerId).Select(item => item.TaxNumber).FirstOrDefaultAsync(cancellationToken)
            : null;
        var receiver = ReceiverTaxNumber(order?.TaxId, customerTaxNumber);
        if (order is null || document.DocumentType != StockDocumentType.MarketplaceSale)
        {
            return (receiver, null, null);
        }

        string? webAddress = order.Channel switch
        {
            SalesChannel.Trendyol => "https://www.trendyol.com",
            SalesChannel.Hepsiburada => "https://www.hepsiburada.com",
            SalesChannel.Ciceksepeti => "https://www.ciceksepeti.com",
            SalesChannel.B2C => await context.B2CIntegrationConfigs.AsNoTracking()
                .Where(config => config.CompanyId == companyId)
                .Select(config => config.StorefrontUrl)
                .FirstOrDefaultAsync(cancellationToken),
            _ => null
        };
        if (string.IsNullOrWhiteSpace(webAddress))
        {
            return (receiver, null, order.Channel == SalesChannel.B2C
                ? $"{document.DocumentNo}: vitrin web adresi kayıtlı değil. Vitrin sistem parametrelerinden kaydedin."
                : $"{document.DocumentNo}: satış kanalının web adresi bilinmiyor.");
        }

        var despatchDate = DeliveryDate(document.PostedAt, document.DocumentDate);
        string? carrierName = null;
        string? carrierTaxNumber = null;
        if (order.Channel == SalesChannel.B2C && order.DeliveryMethod == DeliveryMethod.Cargo)
        {
            if (order.Carrier is null)
            {
                return (receiver, null, $"{document.DocumentNo}: siparişe taşıyıcı atanmamış.");
            }

            if (!IsTaxNumber(order.Carrier.TaxNumber))
            {
                return (receiver, null, $"{document.DocumentNo}: {order.Carrier.Name} taşıyıcısının VKN/TCKN numarası kayıtlı değil. Taşıyıcılar ekranından ekleyin.");
            }

            carrierName = order.Carrier.Name;
            carrierTaxNumber = order.Carrier.TaxNumber;
        }

        var (paymentMethod, paymentDate) = order.Channel != SalesChannel.B2C
            ? (EArchiveInternetSale.IntermediaryPayment, order.OrderDate)
            : order.PaymentMethod switch
            {
                ChannelSalePosting.CardPayment => (EArchiveInternetSale.CardPayment, order.SaleRecordedAt is { } paid ? TurkeyDate(paid) : order.OrderDate),
                ChannelSalePosting.TransferPayment => (EArchiveInternetSale.TransferPayment, order.SaleRecordedAt is { } paid ? TurkeyDate(paid) : order.OrderDate),
                // Kapıda ödemede para teslimde alınır.
                _ => (EArchiveInternetSale.CashOnDeliveryPayment, despatchDate)
            };

        return (receiver, new EArchiveInternetSale(webAddress.Trim(), paymentMethod, paymentDate, carrierName, carrierTaxNumber, despatchDate), null);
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
