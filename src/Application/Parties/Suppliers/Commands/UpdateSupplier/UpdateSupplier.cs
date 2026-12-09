using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Parties.Suppliers;
using Tasko.Domain.Entities;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Parties.Suppliers.Commands.UpdateSupplier;

[Authorize(Roles = RoleSets.PartiesWrite)]
public record UpdateSupplierCommand : PartyCardInput, IRequest
{
    public int SupplierId { get; init; }

    public string Code { get; init; } = string.Empty;

    public bool IsActive { get; init; }
}

public class UpdateSupplierCommandValidator : AbstractValidator<UpdateSupplierCommand>
{
    public UpdateSupplierCommandValidator()
    {
        Include(new PartyCardInputValidator());
        RuleFor(command => command.Code).NotEmpty().MaximumLength(16).WithMessage("Kart kodu zorunludur.");
    }
}

public class UpdateSupplierCommandHandler : IRequestHandler<UpdateSupplierCommand>
{
    private readonly IApplicationDbContext _context;

    public UpdateSupplierCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(UpdateSupplierCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var supplier = await _context.Suppliers
            .SingleOrDefaultAsync(card => card.Id == request.SupplierId && card.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.SupplierId, supplier);

        var code = request.Code.Trim();
        if (!string.Equals(supplier.Code, code, StringComparison.Ordinal)
            && await SupplierCardLock.HasMovementAsync(_context, companyId, supplier.Id, cancellationToken))
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Code), "Hareket görmüş tedarikçi kartının kodu değiştirilemez. Kartı pasife alın.")]);
        }

        var taken = await _context.Suppliers.AnyAsync(
            card => card.CompanyId == companyId && card.Id != supplier.Id && card.Code == code,
            cancellationToken);
        if (taken)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Code), "Bu kart kodu kullanılıyor.")]);
        }

        supplier.Code = code;
        supplier.IsActive = request.IsActive;
        await PartyCardMapper.ApplyAsync(_context, companyId, supplier, request, Supplier.DefaultAccountCategory, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
