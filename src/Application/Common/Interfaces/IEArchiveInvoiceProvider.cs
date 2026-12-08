using Tasko.Domain.Enums;

namespace Tasko.Application.Common.Interfaces;

public interface IEArchiveInvoiceProvider
{
    EArchiveProvider Provider { get; }

    Task<string> IssueAsync(EArchiveDraft draft, EArchiveConnection? connection, CancellationToken cancellationToken);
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
    IReadOnlyList<EArchiveDraftLine> Lines);

public record EArchiveDraftLine(string Name, decimal Quantity, decimal UnitPrice);
