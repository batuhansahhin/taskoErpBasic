using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Parties;
using Tasko.Application.Common.Security;
using Tasko.Domain.Entities;

namespace Tasko.Application.Parties.Suppliers.Commands.CreateSupplier;

[Authorize(Roles = RoleSets.PartiesWrite)]
public record CreateSupplierCommand : PartyCardInput, IRequest<int>;

public class CreateSupplierCommandHandler : IRequestHandler<CreateSupplierCommand, int>
{
    private readonly IApplicationDbContext _context;

    public CreateSupplierCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CreateSupplierCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var supplier = new Supplier
        {
            CompanyId = companyId,
            Code = await PartyNumbers.NextAsync(_context, companyId, "Supplier", cancellationToken)
        };
        await PartyCardMapper.ApplyAsync(_context, companyId, supplier, request, Supplier.DefaultAccountCategory, cancellationToken);

        _context.Suppliers.Add(supplier);
        await _context.SaveChangesAsync(cancellationToken);
        return supplier.Id;
    }
}
