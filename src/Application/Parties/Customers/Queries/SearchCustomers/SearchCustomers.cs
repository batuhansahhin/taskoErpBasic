using Tasko.Domain.Enums;
using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Parties;

namespace Tasko.Application.Parties.Customers.Queries.SearchCustomers;

[Authorize(Roles = RoleSets.PartiesRead)]
public record SearchCustomersQuery(string? Term) : IRequest<IReadOnlyList<CustomerListItemDto>>;

public class SearchCustomersQueryHandler : IRequestHandler<SearchCustomersQuery, IReadOnlyList<CustomerListItemDto>>
{
    private readonly IApplicationDbContext _context;

    public SearchCustomersQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<CustomerListItemDto>> Handle(SearchCustomersQuery request, CancellationToken cancellationToken)
    {
        var term = request.Term?.Trim();
        if (string.IsNullOrEmpty(term))
        {
            return [];
        }

        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var lowered = term.ToLower();

        var cards = await _context.Customers
            .AsNoTracking()
            .Where(card => card.CompanyId == companyId
                && card.IsActive
                && (card.Name.ToLower().Contains(lowered)
                    || card.Contacts.Any(contact => contact.Value.ToLower().Contains(lowered))))
            .OrderBy(card => card.Name)
            .Take(8)
            .Select(card => new CustomerListItemDto
            {
                Id = card.Id,
                Code = card.Code,
                Name = card.Name,
                Phone = card.Contacts.Where(contact => contact.ContactType == PartyContactType.Mobile || contact.ContactType == PartyContactType.Phone).Select(contact => contact.Value).FirstOrDefault(),
                CreditLimit = card.CreditLimit,
                IsActive = card.IsActive
            })
            .ToListAsync(cancellationToken);

        foreach (var card in cards)
        {
            card.Balance = await CustomerBalances.OfAsync(_context, companyId, card.Id, cancellationToken);
        }

        return cards;
    }
}
