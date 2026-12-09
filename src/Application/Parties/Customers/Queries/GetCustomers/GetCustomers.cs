using Tasko.Domain.Enums;
using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Parties;

namespace Tasko.Application.Parties.Customers.Queries.GetCustomers;

[Authorize(Roles = RoleSets.PartiesRead)]
public record GetCustomersQuery : IRequest<IReadOnlyList<CustomerListItemDto>>;

public class GetCustomersQueryHandler : IRequestHandler<GetCustomersQuery, IReadOnlyList<CustomerListItemDto>>
{
    private readonly IApplicationDbContext _context;

    public GetCustomersQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<CustomerListItemDto>> Handle(GetCustomersQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);

        var cards = await _context.Customers
            .AsNoTracking()
            .Where(card => card.CompanyId == companyId)
            .OrderBy(card => card.Code)
            .Select(card => new CustomerListItemDto
            {
                Id = card.Id,
                Code = card.Code,
                Name = card.Name,
                PartyKind = card.PartyKind,
                AccountCategory = card.AccountCategory,
                TaxNumber = card.TaxNumber,
                IsEInvoiceTaxpayer = card.IsEInvoiceTaxpayer,
                IsEDespatchTaxpayer = card.IsEDespatchTaxpayer,
                Phone = card.Contacts.Where(contact => contact.ContactType == PartyContactType.Mobile || contact.ContactType == PartyContactType.Phone).Select(contact => contact.Value).FirstOrDefault(),
                CreditLimit = card.CreditLimit,
                IsActive = card.IsActive
            })
            .ToListAsync(cancellationToken);

        var balances = await _context.CustomerLedgerEntries
            .AsNoTracking()
            .Where(entry => entry.CompanyId == companyId)
            .GroupBy(entry => entry.CustomerId)
            .Select(group => new { CustomerId = group.Key, Balance = group.Sum(entry => entry.Amount) })
            .ToListAsync(cancellationToken);

        var byCustomer = balances.ToDictionary(item => item.CustomerId, item => item.Balance);
        foreach (var card in cards)
        {
            if (byCustomer.TryGetValue(card.Id, out var balance))
            {
                card.Balance = balance;
            }
        }

        return cards;
    }
}
