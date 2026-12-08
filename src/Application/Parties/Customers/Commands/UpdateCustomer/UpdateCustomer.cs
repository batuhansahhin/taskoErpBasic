using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Parties.Customers;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Parties.Customers.Commands.UpdateCustomer;

[Authorize(Roles = RoleSets.PartiesWrite)]
public record UpdateCustomerCommand : IRequest
{
    public int CustomerId { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string? Phone { get; init; }

    public decimal CreditLimit { get; init; }

    public string? Note { get; init; }

    public bool IsActive { get; init; }

    public PartyKind PartyKind { get; init; } = PartyKind.Company;

    public string? InvoiceCity { get; init; }

    public string? InvoiceDistrict { get; init; }

    public string? InvoiceAddress { get; init; }
}

public class UpdateCustomerCommandValidator : AbstractValidator<UpdateCustomerCommand>
{
    public UpdateCustomerCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(200).WithMessage("Müşteri adı zorunludur.");
        RuleFor(command => command.Code).NotEmpty().MaximumLength(16).WithMessage("Kart kodu zorunludur.");
        RuleFor(command => command.Phone).MaximumLength(32);
        RuleFor(command => command.Note).MaximumLength(500);
        RuleFor(command => command.CreditLimit).GreaterThanOrEqualTo(0).WithMessage("Kredi limiti negatif olamaz.");
        RuleFor(command => command.InvoiceCity).MaximumLength(80);
        RuleFor(command => command.InvoiceDistrict).MaximumLength(80);
        RuleFor(command => command.InvoiceAddress).MaximumLength(500);
    }
}

public class UpdateCustomerCommandHandler : IRequestHandler<UpdateCustomerCommand>
{
    private readonly IApplicationDbContext _context;

    public UpdateCustomerCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(UpdateCustomerCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var customer = await _context.Customers
            .SingleOrDefaultAsync(card => card.Id == request.CustomerId && card.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.CustomerId, customer);

        var code = request.Code.Trim();
        if (!string.Equals(customer.Code, code, StringComparison.Ordinal)
            && await CustomerCardLock.HasMovementAsync(_context, companyId, customer.Id, cancellationToken))
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Code), "Hareket görmüş müşteri kartının kodu değiştirilemez. Kartı pasife alın.")]);
        }

        var taken = await _context.Customers.AnyAsync(
            card => card.CompanyId == companyId && card.Id != customer.Id && card.Code == code,
            cancellationToken);
        if (taken)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Code), "Bu kart kodu kullanılıyor.")]);
        }

        customer.Code = code;
        customer.Name = request.Name.Trim();
        customer.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
        customer.CreditLimit = request.CreditLimit;
        customer.Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        customer.IsActive = request.IsActive;
        customer.PartyKind = request.PartyKind == 0 ? PartyKind.Company : request.PartyKind;
        customer.InvoiceCity = string.IsNullOrWhiteSpace(request.InvoiceCity) ? null : request.InvoiceCity.Trim();
        customer.InvoiceDistrict = string.IsNullOrWhiteSpace(request.InvoiceDistrict) ? null : request.InvoiceDistrict.Trim();
        customer.InvoiceAddress = string.IsNullOrWhiteSpace(request.InvoiceAddress) ? null : request.InvoiceAddress.Trim();
        await _context.SaveChangesAsync(cancellationToken);
    }
}
