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

    public DateOnly DocumentDate { get; init; }

    public string CustomerName { get; init; } = string.Empty;

    public decimal Total { get; init; }

    public bool IsInvoiced { get; init; }

    public string? InvoiceNo { get; init; }

    public EArchiveProvider? Provider { get; init; }

    public bool IsDemo { get; init; }
}

public class GetEArchivePoolQueryHandler : IRequestHandler<GetEArchivePoolQuery, IReadOnlyList<EArchivePoolItemDto>>
{
    private readonly IApplicationDbContext _context;

    public GetEArchivePoolQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<EArchivePoolItemDto>> Handle(GetEArchivePoolQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var cancelled = _context.MarketplaceOrders
            .Where(order => order.CompanyId == companyId && order.Status == MarketplaceOrderStatus.Cancelled)
            .Select(order => order.StockDocumentId);
        var rows = await (
            from document in _context.StockDocuments.AsNoTracking()
            where document.CompanyId == companyId
                && document.Status == DocumentStatus.Posted
                && document.IsInvoiced == request.Invoiced
                && document.DocumentType == StockDocumentType.MarketplaceSale
                && _context.MarketplaceOrders.Any(order => order.StockDocumentId == document.Id && order.Status == MarketplaceOrderStatus.Shipped)
                && !cancelled.Contains(document.Id)
            orderby document.DocumentDate descending, document.Id descending
            select new
            {
                document.Id,
                document.DocumentNo,
                document.DocumentType,
                document.DocumentDate,
                document.IsInvoiced,
                document.InvoiceNo,
                document.EArchiveProvider,
                CustomerName = _context.MarketplaceOrders
                    .Where(order => order.StockDocumentId == document.Id)
                    .Select(order => order.CustomerName)
                    .FirstOrDefault(),
                Total = document.Lines.Sum(line => line.Quantity * line.UnitPrice)
            })
            .ToListAsync(cancellationToken);

        return rows.Select(row => new EArchivePoolItemDto
        {
            Id = row.Id,
            DocumentNo = row.DocumentNo,
            DocumentType = row.DocumentType,
            DocumentDate = row.DocumentDate,
            CustomerName = string.IsNullOrWhiteSpace(row.CustomerName) ? "Perakende" : row.CustomerName,
            Total = row.Total,
            IsInvoiced = row.IsInvoiced,
            InvoiceNo = row.InvoiceNo,
            Provider = row.EArchiveProvider,
            IsDemo = row.InvoiceNo != null
                && row.InvoiceNo.StartsWith("EA-DEMO-", StringComparison.OrdinalIgnoreCase)
        }).ToList();
    }
}
