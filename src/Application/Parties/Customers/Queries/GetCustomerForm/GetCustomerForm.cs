using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Parties;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Parties.Customers.Queries.GetCustomerForm;

[Authorize(Roles = RoleSets.PartiesRead)]
public record GetCustomerFormQuery : IRequest<PartyFormDto>;

public class GetCustomerFormQueryHandler : IRequestHandler<GetCustomerFormQuery, PartyFormDto>
{
    private readonly IApplicationDbContext _context;

    public GetCustomerFormQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<PartyFormDto> Handle(GetCustomerFormQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        return new PartyFormDto
        {
            NextCode = await PartyNumbers.PeekAsync(_context, companyId, "Customer", cancellationToken)
        };
    }
}
