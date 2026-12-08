using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Parties.Suppliers;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Parties.Suppliers.Commands.DeleteSupplier;

[Authorize(Roles = RoleSets.PartiesWrite)]
public record DeleteSupplierCommand(int Id) : IRequest;

public class DeleteSupplierCommandHandler : IRequestHandler<DeleteSupplierCommand>
{
    private readonly IApplicationDbContext _context;

    public DeleteSupplierCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(DeleteSupplierCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var supplier = await _context.Suppliers
            .SingleOrDefaultAsync(card => card.Id == request.Id && card.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.Id, supplier);

        if (await SupplierCardLock.HasMovementAsync(_context, companyId, supplier.Id, cancellationToken))
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Id), "Hareket görmüş tedarikçi kartı silinemez. Kartı pasife alın.")]);
        }

        _context.Suppliers.Remove(supplier);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
