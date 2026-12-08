using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Reports.Queries.GetCustomerBalances;

[Authorize(Roles = RoleSets.Finance)]
public record GetCustomerBalancesQuery : IRequest<CustomerBalanceReportDto>;

public class CustomerBalanceReportDto
{
    public IReadOnlyList<CustomerBalanceRowDto> Items { get; init; } = [];

    public decimal Debit { get; init; }

    public decimal Credit { get; init; }

    public decimal Balance { get; init; }
}

public class CustomerBalanceRowDto
{
    public int CustomerId { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public decimal Debit { get; init; }

    public decimal Credit { get; init; }

    public decimal Balance { get; init; }
}

public class GetCustomerBalancesQueryHandler : IRequestHandler<GetCustomerBalancesQuery, CustomerBalanceReportDto>
{
    private readonly IApplicationDbContext _context;

    public GetCustomerBalancesQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<CustomerBalanceReportDto> Handle(GetCustomerBalancesQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var customers = await _context.Customers.AsNoTracking()
            .Where(customer => customer.CompanyId == companyId)
            .OrderBy(customer => customer.Code)
            .Select(customer => new { customer.Id, customer.Code, customer.Name })
            .ToListAsync(cancellationToken);
        var entries = await _context.CustomerLedgerEntries.AsNoTracking()
            .Where(entry => entry.CompanyId == companyId)
            .Select(entry => new { entry.CustomerId, entry.Amount })
            .ToListAsync(cancellationToken);

        var items = customers.Select(customer =>
        {
            var amounts = entries.Where(entry => entry.CustomerId == customer.Id).Select(entry => entry.Amount).ToList();
            return new CustomerBalanceRowDto
            {
                CustomerId = customer.Id,
                Code = customer.Code,
                Name = customer.Name,
                Debit = amounts.Where(amount => amount > 0).Sum(),
                Credit = amounts.Where(amount => amount < 0).Sum(amount => -amount),
                Balance = amounts.Sum()
            };
        }).ToList();

        return new CustomerBalanceReportDto
        {
            Items = items,
            Debit = items.Sum(item => item.Debit),
            Credit = items.Sum(item => item.Credit),
            Balance = items.Sum(item => item.Balance)
        };
    }
}
