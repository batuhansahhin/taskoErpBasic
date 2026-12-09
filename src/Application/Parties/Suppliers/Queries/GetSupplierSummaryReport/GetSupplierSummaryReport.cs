using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;

namespace Tasko.Application.Parties.Suppliers.Queries.GetSupplierSummaryReport;

[Authorize(Roles = RoleSets.PartiesRead)]
public record GetSupplierSummaryReportQuery(int SupplierId, int? Year) : IRequest<PartySummaryReportDto>;

public class GetSupplierSummaryReportQueryHandler : IRequestHandler<GetSupplierSummaryReportQuery, PartySummaryReportDto>
{
    private static readonly string[] Categories = ["Alım", "Ödeme", "Cari Devir"];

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

        // SupplierLedgerEntry: PurchasePayable (+) is supplier credit (alacak), Payment (-) is supplier debit (borç).
        var lines = rawEntries.Select(entry => new PartyLedgerReportLine(
            entry.TransactionDate,
            MapCategory(entry.EntryType),
            entry.Amount < 0 ? Math.Abs(entry.Amount) : 0m,
            entry.Amount > 0 ? entry.Amount : 0m
        )).ToList();

        return PartySummaryReportBuilder.Build(lines, Categories, request.Year);
    }

    private static string MapCategory(SupplierLedgerEntryType type) => type switch
    {
        SupplierLedgerEntryType.PurchasePayable => "Alım",
        SupplierLedgerEntryType.Payment => "Ödeme",
        SupplierLedgerEntryType.OpeningBalance => "Cari Devir",
        _ => "Diğer"
    };
}
