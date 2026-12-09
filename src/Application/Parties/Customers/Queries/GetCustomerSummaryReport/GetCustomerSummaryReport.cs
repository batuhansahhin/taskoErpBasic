using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Parties.Customers.Queries.GetCustomerSummaryReport;

[Authorize(Roles = RoleSets.PartiesRead)]
public record GetCustomerSummaryReportQuery(int CustomerId, int? Year) : IRequest<PartySummaryReportDto>;

public class GetCustomerSummaryReportQueryHandler : IRequestHandler<GetCustomerSummaryReportQuery, PartySummaryReportDto>
{
    private readonly IApplicationDbContext _context;

    public GetCustomerSummaryReportQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<PartySummaryReportDto> Handle(GetCustomerSummaryReportQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var exists = await _context.Customers
            .AsNoTracking()
            .AnyAsync(card => card.Id == request.CustomerId && card.CompanyId == companyId, cancellationToken);
        if (!exists)
        {
            throw new NotFoundException(request.CustomerId.ToString(), nameof(Domain.Entities.Customer));
        }

        var rawEntries = await _context.CustomerLedgerEntries
            .AsNoTracking()
            .Where(entry => entry.CompanyId == companyId && entry.CustomerId == request.CustomerId)
            .Select(entry => new { entry.TransactionDate, entry.EntryType, entry.Amount })
            .ToListAsync(cancellationToken);

        var lines = rawEntries.Select(entry =>
        {
            var (debit, credit) = PartyLedgerDirection.Customer(entry.Amount);
            return new PartyLedgerReportLine(entry.TransactionDate, PartyLedgerDirection.Category(entry.EntryType), debit, credit);
        }).ToList();

        return PartySummaryReportBuilder.Build(lines, PartyLedgerDirection.CustomerCategories, request.Year);
    }
}
