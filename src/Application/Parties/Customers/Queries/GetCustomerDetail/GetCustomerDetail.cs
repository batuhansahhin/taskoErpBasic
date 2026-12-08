using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Parties;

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

        return new CustomerDetailDto
        {
            Id = customer.Id,
            Code = customer.Code,
            Name = customer.Name,
            Phone = customer.Phone,
            CreditLimit = customer.CreditLimit,
            Note = customer.Note,
            IsB2BDealer = customer.IsB2BDealer,
            DealerLoginCode = customer.DealerLoginCode,
            HasDealerPassword = !string.IsNullOrWhiteSpace(customer.DealerPasswordHash),
            IsActive = customer.IsActive,
            CodeLocked = entries.Count > 0 || hasDocument,
            PartyKind = customer.PartyKind,
            InvoiceCity = customer.InvoiceCity,
            InvoiceDistrict = customer.InvoiceDistrict,
            InvoiceAddress = customer.InvoiceAddress,
            Balance = entries.Sum(entry => entry.Amount),
            Entries = entries
        };
    }
}
