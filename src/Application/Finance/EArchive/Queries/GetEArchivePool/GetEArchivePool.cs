using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;

namespace Tasko.Application.Finance.EArchive.Queries.GetEArchivePool;

[Authorize(Roles = RoleSets.Finance)]
public record GetEArchivePoolQuery(bool Invoiced) : IRequest<IReadOnlyList<EArchivePoolItemDto>>;

public class EArchivePoolItemDto
{
    public int Id { get; init; }

    public string DocumentNo { get; init; } = string.Empty;

    public StockDocumentType DocumentType { get; init; }

    /// <summary>Mağaza, Vitrin, pazaryeri adı veya İade.</summary>
    public string Channel { get; init; } = string.Empty;

    public DateOnly DocumentDate { get; init; }

    public string CustomerName { get; init; } = string.Empty;

    public decimal Total { get; init; }

    public bool IsInvoiced { get; init; }

    public string? InvoiceNo { get; init; }

    public EArchiveProvider? Provider { get; init; }

    public bool IsDemo { get; init; }

    /// <summary>İade belgesinde bağlı satış belgesi ve faturası.</summary>
    public string? SourceDocumentNo { get; init; }

    public string? SourceInvoiceNo { get; init; }

    /// <summary>Daha önce iptal edilen fatura numarası (yeniden faturalanacak belge).</summary>
    public string? CancelledInvoiceNo { get; init; }

    /// <summary>Son fatura kesme günü: teslimden (işlenme günü) itibaren 7 gün.</summary>
    public DateOnly InvoiceDueDate { get; init; }

    /// <summary>Faturalanmamış ve son fatura kesme günü geçmiş.</summary>
    public bool IsOverdue { get; init; }
}

public class GetEArchivePoolQueryHandler : IRequestHandler<GetEArchivePoolQuery, IReadOnlyList<EArchivePoolItemDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;

    public GetEArchivePoolQueryHandler(IApplicationDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<EArchivePoolItemDto>> Handle(GetEArchivePoolQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        // SQLite APPLY desteklemez: belgeler düz okunur, sipariş, cari, kaynak ve satırlar ayrı sorgularla eşlenir.
        var rows = await EArchiveDocuments.Eligible(_context, companyId).AsNoTracking()
            .Where(document => document.IsInvoiced == request.Invoiced)
            .OrderByDescending(document => document.DocumentDate)
            .ThenByDescending(document => document.Id)
            .Select(document => new
            {
                document.Id,
                document.DocumentNo,
                document.DocumentType,
                document.DocumentDate,
                document.IsInvoiced,
                document.InvoiceNo,
                document.EArchiveProvider,
                document.CancelledInvoiceNo,
                document.CustomerId,
                document.SourceDocumentId,
                document.PostedAt
            })
            .ToListAsync(cancellationToken);

        var ids = rows.Select(row => row.Id).ToList();
        var saleIds = rows.Select(row => row.DocumentType == StockDocumentType.ReturnIn ? row.SourceDocumentId : row.Id)
            .OfType<int>().Distinct().ToList();
        var orders = (await _context.MarketplaceOrders.AsNoTracking()
                .Where(order => order.StockDocumentId != null && saleIds.Contains(order.StockDocumentId.Value))
                .Select(order => new { SaleId = order.StockDocumentId!.Value, order.CustomerName, order.Channel })
                .ToListAsync(cancellationToken))
            .GroupBy(order => order.SaleId)
            .ToDictionary(group => group.Key, group => group.First());
        var customerIds = rows.Select(row => row.CustomerId).OfType<int>().Distinct().ToList();
        var customers = await _context.Customers.AsNoTracking()
            .Where(customer => customerIds.Contains(customer.Id))
            .ToDictionaryAsync(customer => customer.Id, customer => customer.Name, cancellationToken);
        var sourceIds = rows.Select(row => row.SourceDocumentId).OfType<int>().Distinct().ToList();
        var sources = await _context.StockDocuments.AsNoTracking()
            .Where(source => sourceIds.Contains(source.Id))
            .Select(source => new { source.Id, source.DocumentNo, source.InvoiceNo })
            .ToDictionaryAsync(source => source.Id, cancellationToken);
        var totals = (await _context.StockDocumentLines.AsNoTracking()
                .Where(line => ids.Contains(line.StockDocumentId))
                .Select(line => new { line.StockDocumentId, line.Quantity, line.UnitPrice })
                .ToListAsync(cancellationToken))
            .GroupBy(line => line.StockDocumentId)
            .ToDictionary(group => group.Key, group => group.Sum(line => line.Quantity * line.UnitPrice));

        var today = EArchiveDocuments.TurkeyDate(_timeProvider.GetUtcNow());
        return rows.Select(row =>
        {
            var dueDate = EArchiveDocuments.DeliveryDate(row.PostedAt, row.DocumentDate).AddDays(EArchiveDocuments.InvoiceDueDays);
            var saleId = row.DocumentType == StockDocumentType.ReturnIn ? row.SourceDocumentId : row.Id;
            var order = saleId is int id && orders.TryGetValue(id, out var found) ? found : null;
            var source = row.SourceDocumentId is int sourceId && sources.TryGetValue(sourceId, out var linked) ? linked : null;
            var customerName = row.CustomerId is int customerId ? customers.GetValueOrDefault(customerId) : null;
            return new EArchivePoolItemDto
            {
                Id = row.Id,
                DocumentNo = row.DocumentNo,
                DocumentType = row.DocumentType,
                Channel = EArchiveDocuments.Channel(row.DocumentType, order?.Channel),
                DocumentDate = row.DocumentDate,
                CustomerName = !string.IsNullOrWhiteSpace(order?.CustomerName)
                    ? order.CustomerName
                    : string.IsNullOrWhiteSpace(customerName) ? "Perakende" : customerName,
                Total = decimal.Round(totals.GetValueOrDefault(row.Id), 2, MidpointRounding.AwayFromZero),
                IsInvoiced = row.IsInvoiced,
                InvoiceNo = row.InvoiceNo,
                Provider = row.EArchiveProvider,
                IsDemo = row.InvoiceNo != null
                    && row.InvoiceNo.StartsWith("EA-DEMO-", StringComparison.OrdinalIgnoreCase),
                SourceDocumentNo = source?.DocumentNo,
                SourceInvoiceNo = source?.InvoiceNo,
                CancelledInvoiceNo = row.CancelledInvoiceNo,
                InvoiceDueDate = dueDate,
                IsOverdue = !row.IsInvoiced && today > dueDate
            };
        }).ToList();
    }
}
