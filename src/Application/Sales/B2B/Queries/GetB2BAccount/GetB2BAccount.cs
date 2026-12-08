using Tasko.Application.Common.Interfaces;
using Tasko.Application.Parties;

namespace Tasko.Application.Sales.B2B.Queries.GetB2BAccount;

public record GetB2BAccountQuery(int CustomerId) : IRequest<B2BAccountDto>;

public class B2BAccountDto
{
    public decimal CreditLimit { get; init; }

    public decimal CurrentBalance { get; init; }

    public decimal RemainingLimit { get; init; }

    public IReadOnlyList<CustomerLedgerItemDto> Entries { get; init; } = [];
}

public class GetB2BAccountQueryHandler : IRequestHandler<GetB2BAccountQuery, B2BAccountDto>
{
    private readonly IApplicationDbContext _context;

    public GetB2BAccountQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<B2BAccountDto> Handle(GetB2BAccountQuery request, CancellationToken cancellationToken)
    {
        var customer = await B2BDealers.RequireAsync(_context, request.CustomerId, cancellationToken);
        var balance = await CustomerBalances.OfAsync(_context, customer.CompanyId, customer.Id, cancellationToken);
        var entries = await _context.CustomerLedgerEntries.AsNoTracking()
            .Where(entry => entry.CompanyId == customer.CompanyId && entry.CustomerId == customer.Id)
            .OrderByDescending(entry => entry.TransactionDate)
            .ThenByDescending(entry => entry.Id)
            .Select(entry => new CustomerLedgerItemDto
            {
                Id = entry.Id,
                EntryType = entry.EntryType,
                TransactionDate = entry.TransactionDate,
                Amount = entry.Amount,
                PaymentMethod = entry.PaymentMethod,
                DocumentNo = entry.StockDocument != null ? entry.StockDocument.DocumentNo : null,
                Note = entry.Note
            })
            .ToListAsync(cancellationToken);

        return new B2BAccountDto
        {
            CreditLimit = customer.CreditLimit,
            CurrentBalance = balance,
            RemainingLimit = customer.CreditLimit - balance,
            Entries = entries
        };
    }
}
