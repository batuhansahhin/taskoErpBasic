using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Parties;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Parties.Suppliers.Queries.GetSupplierForm;

[Authorize(Roles = RoleSets.PartiesRead)]
public record GetSupplierFormQuery : IRequest<PartyFormDto>;

public class GetSupplierFormQueryHandler : IRequestHandler<GetSupplierFormQuery, PartyFormDto>
{
    private readonly IApplicationDbContext _context;

    public GetSupplierFormQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<PartyFormDto> Handle(GetSupplierFormQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        return new PartyFormDto
        {
            NextCode = await PartyNumbers.PeekAsync(_context, companyId, "Supplier", cancellationToken)
        };
    }
}
