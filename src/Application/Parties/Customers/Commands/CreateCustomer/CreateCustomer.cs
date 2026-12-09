using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Parties;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Parties.Customers.Commands.CreateCustomer;

[Authorize(Roles = RoleSets.PartiesWrite)]
public record CreateCustomerCommand : PartyCardInput, IRequest<int>
{
    public decimal CreditLimit { get; init; }

    public RiskLimitAction RiskLimitAction { get; init; } = RiskLimitAction.Warn;

    public bool IsBlacklisted { get; init; }

    public bool IsB2BDealer { get; init; }

    public string? DealerLoginCode { get; init; }

    public string? DealerPassword { get; init; }
}

public class CreateCustomerCommandHandler : IRequestHandler<CreateCustomerCommand, int>
{
    private readonly IApplicationDbContext _context;
    private readonly IDealerPasswordHasher _passwords;

    public CreateCustomerCommandHandler(IApplicationDbContext context, IDealerPasswordHasher passwords)
    {
        _context = context;
        _passwords = passwords;
    }

    public async Task<int> Handle(CreateCustomerCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var customer = new Customer
        {
            CompanyId = companyId,
            Code = await PartyNumbers.NextAsync(_context, companyId, "Customer", cancellationToken),
            CreditLimit = request.CreditLimit,
            RiskLimitAction = request.RiskLimitAction == 0 ? RiskLimitAction.Warn : request.RiskLimitAction,
            IsBlacklisted = request.IsBlacklisted
        };
        await PartyCardMapper.ApplyAsync(_context, companyId, customer, request, Customer.DefaultAccountCategory, cancellationToken);
        await DealerCredentials.ApplyAsync(
            _context,
            _passwords,
            customer,
            request.IsB2BDealer,
            request.DealerLoginCode,
            request.DealerPassword,
            cancellationToken);

        _context.Customers.Add(customer);
        await _context.SaveChangesAsync(cancellationToken);
        return customer.Id;
    }

}
