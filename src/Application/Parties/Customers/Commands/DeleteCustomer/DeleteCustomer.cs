using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Parties.Customers;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Parties.Customers.Commands.DeleteCustomer;

[Authorize(Roles = RoleSets.PartiesWrite)]
public record DeleteCustomerCommand(int Id) : IRequest;

public class DeleteCustomerCommandHandler : IRequestHandler<DeleteCustomerCommand>
{
    private readonly IApplicationDbContext _context;

    public DeleteCustomerCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(DeleteCustomerCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var customer = await _context.Customers
            .SingleOrDefaultAsync(card => card.Id == request.Id && card.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.Id, customer);

        if (customer.IsRetailDefault)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Id), RetailCustomer.LockedMessage)]);
        }

        if (await CustomerCardLock.HasMovementAsync(_context, companyId, customer.Id, cancellationToken))
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Id), "Hareket görmüş müşteri kartı silinemez. Kartı pasife alın.")]);
        }

        _context.Customers.Remove(customer);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
