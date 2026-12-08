using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Parties.Suppliers;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Parties.Suppliers.Commands.UpdateSupplier;

[Authorize(Roles = RoleSets.PartiesWrite)]
public record UpdateSupplierCommand : IRequest
{
    public int SupplierId { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public PartyKind PartyKind { get; init; } = PartyKind.Company;

    public string? InvoiceCity { get; init; }

    public string? InvoiceDistrict { get; init; }

    public string? InvoiceAddress { get; init; }

    public bool IsActive { get; init; }
}

public class UpdateSupplierCommandValidator : AbstractValidator<UpdateSupplierCommand>
{
    public UpdateSupplierCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(200).WithMessage("Tedarikçi adı zorunludur.");
        RuleFor(command => command.Code).NotEmpty().MaximumLength(16).WithMessage("Kart kodu zorunludur.");
        RuleFor(command => command.InvoiceCity).MaximumLength(80);
        RuleFor(command => command.InvoiceDistrict).MaximumLength(80);
        RuleFor(command => command.InvoiceAddress).MaximumLength(500);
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
        supplier.Name = request.Name.Trim();
        supplier.PartyKind = request.PartyKind == 0 ? PartyKind.Company : request.PartyKind;
        supplier.InvoiceCity = string.IsNullOrWhiteSpace(request.InvoiceCity) ? null : request.InvoiceCity.Trim();
        supplier.InvoiceDistrict = string.IsNullOrWhiteSpace(request.InvoiceDistrict) ? null : request.InvoiceDistrict.Trim();
        supplier.InvoiceAddress = string.IsNullOrWhiteSpace(request.InvoiceAddress) ? null : request.InvoiceAddress.Trim();
        supplier.IsActive = request.IsActive;
        await _context.SaveChangesAsync(cancellationToken);
    }
}
