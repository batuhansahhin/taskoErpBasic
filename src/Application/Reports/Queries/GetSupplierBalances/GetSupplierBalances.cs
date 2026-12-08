using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Reports.Queries.GetSupplierBalances;

[Authorize(Roles = RoleSets.Finance)]
public record GetSupplierBalancesQuery : IRequest<SupplierBalanceReportDto>;

public class SupplierBalanceReportDto
{
    public IReadOnlyList<SupplierBalanceReportItemDto> Items { get; init; } = [];

    public decimal Debit { get; init; }

    public decimal Credit { get; init; }

    public decimal Balance { get; init; }
}

public class SupplierBalanceReportItemDto
{
    public int SupplierId { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public decimal Debit { get; init; }

    public decimal Credit { get; init; }

    public decimal Balance { get; init; }
}

public class GetSupplierBalancesQueryHandler : IRequestHandler<GetSupplierBalancesQuery, SupplierBalanceReportDto>
{
    private readonly IApplicationDbContext _context;

    public GetSupplierBalancesQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<SupplierBalanceReportDto> Handle(GetSupplierBalancesQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var suppliers = await _context.Suppliers.AsNoTracking()
            .Where(item => item.CompanyId == companyId)
            .Select(item => new { item.Id, item.Code, item.Name })
            .ToListAsync(cancellationToken);
        var ledger = await _context.SupplierLedgerEntries.AsNoTracking()
            .Where(entry => entry.CompanyId == companyId)
            .GroupBy(entry => entry.SupplierId)
            .Select(group => new
            {
                SupplierId = group.Key,
                Debit = group.Where(entry => entry.Amount > 0).Sum(entry => entry.Amount),
                Credit = group.Where(entry => entry.Amount < 0).Sum(entry => -entry.Amount),
                Balance = group.Sum(entry => entry.Amount)
            })
            .ToListAsync(cancellationToken);

        var items = suppliers
            .Select(supplier =>
            {
                var row = ledger.SingleOrDefault(item => item.SupplierId == supplier.Id);
                return new SupplierBalanceReportItemDto
                {
                    SupplierId = supplier.Id,
                    Code = supplier.Code,
                    Name = supplier.Name,
                    Debit = row?.Debit ?? 0m,
                    Credit = row?.Credit ?? 0m,
                    Balance = row?.Balance ?? 0m
                };
            })
            .OrderBy(item => item.Code)
            .ToList();

        return new SupplierBalanceReportDto
        {
            Items = items,
            Debit = items.Sum(item => item.Debit),
            Credit = items.Sum(item => item.Credit),
            Balance = items.Sum(item => item.Balance)
        };
    }
}
