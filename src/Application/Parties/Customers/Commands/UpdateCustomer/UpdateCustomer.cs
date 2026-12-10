using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Parties.Customers;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Parties.Customers.Commands.UpdateCustomer;

[Authorize(Roles = RoleSets.PartiesWrite)]
public record UpdateCustomerCommand : PartyCardInput, IRequest
{
    public int CustomerId { get; init; }

    public string Code { get; init; } = string.Empty;

    public decimal CreditLimit { get; init; }

    public RiskLimitAction RiskLimitAction { get; init; } = RiskLimitAction.Warn;

    public bool IsBlacklisted { get; init; }

    public bool IsActive { get; init; }
}

public class UpdateCustomerCommandValidator : AbstractValidator<UpdateCustomerCommand>
{
    public UpdateCustomerCommandValidator()
    {
        Include(new PartyCardInputValidator());
        RuleFor(command => command.Code).NotEmpty().MaximumLength(16).WithMessage("Kart kodu zorunludur.");
        RuleFor(command => command.CreditLimit).GreaterThanOrEqualTo(0).WithMessage("Kredi limiti negatif olamaz.");
        RuleFor(command => command.RiskLimitAction).IsInEnum();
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

        if (customer.IsRetailDefault && !request.IsActive)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.IsActive), RetailCustomer.LockedMessage)]);
        }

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
        customer.CreditLimit = request.CreditLimit;
        customer.RiskLimitAction = request.RiskLimitAction == 0 ? RiskLimitAction.Warn : request.RiskLimitAction;
        customer.IsBlacklisted = request.IsBlacklisted;
        customer.IsActive = request.IsActive;
        await PartyCardMapper.ApplyAsync(_context, companyId, customer, request, Customer.DefaultAccountCategory, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
