using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Parties;
using Tasko.Application.Common.Security;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Parties.Suppliers.Commands.CreateSupplier;

[Authorize(Roles = RoleSets.PartiesWrite)]
public record CreateSupplierCommand : IRequest<int>
{
    public string Name { get; init; } = string.Empty;

    public PartyKind PartyKind { get; init; } = PartyKind.Company;

    public string? InvoiceCity { get; init; }

    public string? InvoiceDistrict { get; init; }

    public string? InvoiceAddress { get; init; }
}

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
            Code = await PartyNumbers.NextAsync(_context, companyId, "Supplier", cancellationToken),
            Name = request.Name.Trim(),
            PartyKind = request.PartyKind == 0 ? PartyKind.Company : request.PartyKind,
            InvoiceCity = string.IsNullOrWhiteSpace(request.InvoiceCity) ? null : request.InvoiceCity.Trim(),
            InvoiceDistrict = string.IsNullOrWhiteSpace(request.InvoiceDistrict) ? null : request.InvoiceDistrict.Trim(),
            InvoiceAddress = string.IsNullOrWhiteSpace(request.InvoiceAddress) ? null : request.InvoiceAddress.Trim()
        };

        _context.Suppliers.Add(supplier);
        await _context.SaveChangesAsync(cancellationToken);
        return supplier.Id;
    }
}
