using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;

namespace Tasko.Application.Parties.Customers.Queries.GetCustomerSummaryReport;

[Authorize(Roles = RoleSets.PartiesRead)]
public record GetCustomerSummaryReportQuery(int CustomerId, int? Year) : IRequest<PartySummaryReportDto>;

public class GetCustomerSummaryReportQueryHandler : IRequestHandler<GetCustomerSummaryReportQuery, PartySummaryReportDto>
{
    private static readonly string[] Categories = ["Satış", "Tahsilat", "İade", "Cari Devir"];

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

        var lines = rawEntries.Select(entry => new PartyLedgerReportLine(
            entry.TransactionDate,
            MapCategory(entry.EntryType),
            entry.Amount > 0 ? entry.Amount : 0m,
            entry.Amount < 0 ? Math.Abs(entry.Amount) : 0m
        )).ToList();

        return PartySummaryReportBuilder.Build(lines, Categories, request.Year);
    }

    private static string MapCategory(CustomerLedgerEntryType type) => type switch
    {
        CustomerLedgerEntryType.CreditSale => "Satış",
        CustomerLedgerEntryType.Collection => "Tahsilat",
        CustomerLedgerEntryType.ReturnCredit => "İade",
        CustomerLedgerEntryType.OpeningBalance => "Cari Devir",
        _ => "Diğer"
    };
}
