using Tasko.Domain.Enums;

namespace Tasko.Application.Common.Interfaces;

public interface IEArchiveInvoiceProvider
{
    EArchiveProvider Provider { get; }

    /// <summary>Faturayı keser; başarısızsa <see cref="InvalidOperationException"/>.</summary>
    Task<EArchiveIssueResult> IssueAsync(EArchiveDraft draft, EArchiveConnection? connection, CancellationToken cancellationToken);

    /// <summary>Sağlayıcıda kesilmiş faturayı iptal eder; başarısızsa <see cref="InvalidOperationException"/>.</summary>
    Task CancelAsync(EArchiveCancellation cancellation, EArchiveConnection? connection, CancellationToken cancellationToken);
}

public record EArchiveConnection(
    string BaseUrl,
    string ApiKey,
    string ApiSecret,
    string CompanyOrSupplierId);

public record EArchiveDraft(
    string DocumentNo,
    StockDocumentType DocumentType,
    DateOnly DocumentDate,
    string CustomerName,
    decimal Total,
    IReadOnlyList<EArchiveDraftLine> Lines,
    string? ReferenceInvoiceNo = null)
{
    /// <summary>ERP'nin ürettiği evrensel tekil numara (UUID); aynı belgenin yeniden denemesinde değişmez.</summary>
    public Guid Ettn { get; init; }

    /// <summary>Alıcının VKN (10 hane) veya TCKN (11 hane) numarası; bilinmiyorsa nihai tüketici numarası.</summary>
    public string ReceiverTaxNumber { get; init; } = EArchiveInternetSale.FinalConsumerTaxNumber;

    /// <summary>İnternet üzerinden yapılan satışta (vitrin, pazaryeri) faturaya eklenen zorunlu bilgiler; mağaza satışında boştur.</summary>
    public EArchiveInternetSale? InternetSale { get; init; }
}

/// <summary>E-arşiv internet satışı bilgileri: satış adresi, ödeme şekli ve tarihi, taşıyıcı ve sevk tarihi.</summary>
public record EArchiveInternetSale(
    string WebAddress,
    string PaymentMethod,
    DateOnly PaymentDate,
    string? CarrierName,
    string? CarrierTaxNumber,
    DateOnly DespatchDate)
{
    public const string FinalConsumerTaxNumber = "11111111111";

    public const string Statement = "Bu satış internet üzerinden yapılmıştır.";

    public const string CardPayment = "KREDIKARTI/BANKAKARTI";

    public const string TransferPayment = "EFT/HAVALE";

    public const string CashOnDeliveryPayment = "KAPIDAODEME";

    public const string IntermediaryPayment = "ODEMEARACISI";
}

/// <summary>Sağlayıcının kestiği faturanın numarası ve (döndürdüyse) PDF adresi.</summary>
public record EArchiveIssueResult(string InvoiceNo, string? PdfUrl);

public record EArchiveCancellation(string InvoiceNo, string DocumentNo, string? Reason);

public record EArchiveDraftLine(string Name, decimal Quantity, decimal UnitPrice);
