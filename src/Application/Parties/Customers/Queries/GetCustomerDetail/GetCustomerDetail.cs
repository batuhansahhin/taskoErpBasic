using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Parties;
using Tasko.Domain.Enums;

namespace Tasko.Application.Parties.Customers.Queries.GetCustomerDetail;

[Authorize(Roles = RoleSets.PartiesRead)]
public record GetCustomerDetailQuery(int Id) : IRequest<CustomerDetailDto>;

public class GetCustomerDetailQueryHandler : IRequestHandler<GetCustomerDetailQuery, CustomerDetailDto>
{
    private readonly IApplicationDbContext _context;

    public GetCustomerDetailQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<CustomerDetailDto> Handle(GetCustomerDetailQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var customer = await _context.Customers
            .AsNoTracking()
            .SingleOrDefaultAsync(card => card.Id == request.Id && card.CompanyId == companyId, cancellationToken);

        Guard.Against.NotFound(request.Id, customer);

        var entries = await _context.CustomerLedgerEntries
            .AsNoTracking()
            .Where(entry => entry.CompanyId == companyId && entry.CustomerId == customer.Id)
            .OrderByDescending(entry => entry.TransactionDate)
            .ThenByDescending(entry => entry.Id)
            .Select(entry => new CustomerLedgerItemDto
            {
                Id = entry.Id,
                EntryType = entry.EntryType,
                TransactionDate = entry.TransactionDate,
                Amount = entry.Amount,
                PaymentMethod = entry.PaymentMethod,
                DocumentNo = entry.DocumentNo ?? (entry.StockDocument != null ? entry.StockDocument.DocumentNo : null),
                Note = entry.Note
            })
            .ToListAsync(cancellationToken);

        var hasDocument = await _context.StockDocuments
            .AnyAsync(document => document.CompanyId == companyId && document.CustomerId == customer.Id, cancellationToken);

        var openOrderLines = await _context.StockDocuments
            .AsNoTracking()
            .Where(document => document.CompanyId == companyId
                && document.CustomerId == customer.Id
                && document.Status == DocumentStatus.Draft)
            .SelectMany(document => document.Lines.Select(line => new { line.Quantity, line.UnitPrice, line.UnitCost }))
            .ToListAsync(cancellationToken);
        var openOrderTotal = openOrderLines.Sum(line => line.Quantity * (line.UnitPrice > 0 ? line.UnitPrice : line.UnitCost));

        var detail = PartyCardMapper.Fill(new CustomerDetailDto
        {
            CreditLimit = customer.CreditLimit,
            RiskLimitAction = customer.RiskLimitAction == 0 ? RiskLimitAction.Warn : customer.RiskLimitAction,
            IsBlacklisted = customer.IsBlacklisted,
            OpenOrderTotal = openOrderTotal,
            IsB2BDealer = customer.IsB2BDealer,
            DealerLoginCode = customer.DealerLoginCode,
            HasDealerPassword = !string.IsNullOrWhiteSpace(customer.DealerPasswordHash),
            Balance = entries.Sum(entry => entry.Amount),
            Entries = entries
        }, customer);
        detail.CodeLocked = entries.Count > 0 || hasDocument;
        return detail;
    }
}
