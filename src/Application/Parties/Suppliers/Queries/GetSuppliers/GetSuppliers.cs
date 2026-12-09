using Tasko.Domain.Enums;
using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Parties;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Parties.Suppliers.Queries.GetSuppliers;

[Authorize(Roles = RoleSets.PartiesRead)]
public record GetSuppliersQuery : IRequest<IReadOnlyList<SupplierListItemDto>>;

public class GetSuppliersQueryHandler : IRequestHandler<GetSuppliersQuery, IReadOnlyList<SupplierListItemDto>>
{
    private readonly IApplicationDbContext _context;

    public GetSuppliersQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<SupplierListItemDto>> Handle(GetSuppliersQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);

        var cards = await _context.Suppliers
            .AsNoTracking()
            .Where(card => card.CompanyId == companyId)
            .OrderBy(card => card.Code)
            .Select(card => new SupplierListItemDto
            {
                Id = card.Id,
                Code = card.Code,
                Name = card.Name,
                PartyKind = card.PartyKind,
                AccountCategory = card.AccountCategory,
                TaxNumber = card.TaxNumber,
                IsEInvoiceTaxpayer = card.IsEInvoiceTaxpayer,
                IsEDespatchTaxpayer = card.IsEDespatchTaxpayer,
                IsActive = card.IsActive,
                Phone = card.Contacts.Where(contact => contact.ContactType == PartyContactType.Mobile || contact.ContactType == PartyContactType.Phone).Select(contact => contact.Value).FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        var balances = await _context.SupplierLedgerEntries
            .AsNoTracking()
            .Where(entry => entry.CompanyId == companyId)
            .GroupBy(entry => entry.SupplierId)
            .Select(group => new { SupplierId = group.Key, Balance = group.Sum(entry => entry.Amount) })
            .ToListAsync(cancellationToken);

        foreach (var card in cards)
        {
            card.Balance = balances.SingleOrDefault(item => item.SupplierId == card.Id)?.Balance ?? 0m;
        }

        return cards;
    }
}
