using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Parties;

namespace Tasko.Application.Parties.Customers.Commands.SetCustomerDealer;

[Authorize(Roles = RoleSets.PartiesRead)]
public record SetCustomerDealerCommand : IRequest
{
    public int CustomerId { get; init; }

    public bool IsB2BDealer { get; init; }

    public string? DealerLoginCode { get; init; }

    public string? DealerPassword { get; init; }
}

public class SetCustomerDealerCommandHandler : IRequestHandler<SetCustomerDealerCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly IDealerPasswordHasher _passwords;

    public SetCustomerDealerCommandHandler(IApplicationDbContext context, IDealerPasswordHasher passwords)
    {
        _context = context;
        _passwords = passwords;
    }

    public async Task Handle(SetCustomerDealerCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var customer = await _context.Customers
            .SingleOrDefaultAsync(item => item.Id == request.CustomerId && item.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.CustomerId, customer);
        await DealerCredentials.ApplyAsync(
            _context,
            _passwords,
            customer,
            request.IsB2BDealer,
            request.DealerLoginCode,
            request.DealerPassword,
            cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
