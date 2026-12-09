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
}

public class CreateCustomerCommandHandler : IRequestHandler<CreateCustomerCommand, int>
{
    private readonly IApplicationDbContext _context;

    public CreateCustomerCommandHandler(IApplicationDbContext context)
    {
        _context = context;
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

        _context.Customers.Add(customer);
        await _context.SaveChangesAsync(cancellationToken);
        return customer.Id;
    }

}
