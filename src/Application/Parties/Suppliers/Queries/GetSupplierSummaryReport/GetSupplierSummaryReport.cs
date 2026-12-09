using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Parties.Suppliers.Queries.GetSupplierSummaryReport;

[Authorize(Roles = RoleSets.PartiesRead)]
public record GetSupplierSummaryReportQuery(int SupplierId, int? Year) : IRequest<PartySummaryReportDto>;

public class GetSupplierSummaryReportQueryHandler : IRequestHandler<GetSupplierSummaryReportQuery, PartySummaryReportDto>
{
    private readonly IApplicationDbContext _context;

    public GetSupplierSummaryReportQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<PartySummaryReportDto> Handle(GetSupplierSummaryReportQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var exists = await _context.Suppliers
            .AsNoTracking()
            .AnyAsync(card => card.Id == request.SupplierId && card.CompanyId == companyId, cancellationToken);
        if (!exists)
        {
            throw new NotFoundException(request.SupplierId.ToString(), nameof(Domain.Entities.Supplier));
        }

        var rawEntries = await _context.SupplierLedgerEntries
            .AsNoTracking()
            .Where(entry => entry.CompanyId == companyId && entry.SupplierId == request.SupplierId)
            .Select(entry => new { entry.TransactionDate, entry.EntryType, entry.Amount })
            .ToListAsync(cancellationToken);

        var lines = rawEntries.Select(entry =>
        {
            var (debit, credit) = PartyLedgerDirection.Supplier(entry.Amount);
            return new PartyLedgerReportLine(entry.TransactionDate, PartyLedgerDirection.Category(entry.EntryType), debit, credit);
        }).ToList();

        return PartySummaryReportBuilder.Build(lines, PartyLedgerDirection.SupplierCategories, request.Year);
    }
}
