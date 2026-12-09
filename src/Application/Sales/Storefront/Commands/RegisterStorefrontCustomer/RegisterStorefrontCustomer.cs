using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Entities;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Storefront.Commands.RegisterStorefrontCustomer;

public record RegisterStorefrontCustomerCommand : IRequest<StorefrontAuthDto>
{
    public string FullName { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public string? Phone { get; init; }

    public string Password { get; init; } = string.Empty;
}

public class StorefrontAuthDto
{
    public string AccessToken { get; init; } = string.Empty;

    public int CustomerId { get; init; }

    public string FullName { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;
}

public class RegisterStorefrontCustomerCommandValidator : AbstractValidator<RegisterStorefrontCustomerCommand>
{
    public RegisterStorefrontCustomerCommandValidator()
    {
        RuleFor(command => command.FullName).NotEmpty().MaximumLength(200);
        RuleFor(command => command.Email).NotEmpty().EmailAddress().MaximumLength(200);
        RuleFor(command => command.Phone).MaximumLength(32);
        RuleFor(command => command.Password).NotEmpty().MinimumLength(6).MaximumLength(100)
            .WithMessage("Şifre en az 6 karakter olmalı.");
    }
}

public class RegisterStorefrontCustomerCommandHandler : IRequestHandler<RegisterStorefrontCustomerCommand, StorefrontAuthDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IPortalPasswordHasher _passwords;
    private readonly IStorefrontCustomerSession _session;
    private readonly TimeProvider _time;

    public RegisterStorefrontCustomerCommandHandler(
        IApplicationDbContext context,
        IPortalPasswordHasher passwords,
        IStorefrontCustomerSession session,
        TimeProvider time)
    {
        _context = context;
        _passwords = passwords;
        _session = session;
        _time = time;
    }

    public async Task<StorefrontAuthDto> Handle(RegisterStorefrontCustomerCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var email = request.Email.Trim().ToLowerInvariant();
        var exists = await _context.StorefrontCustomers.AnyAsync(
            item => item.CompanyId == companyId && item.Email == email,
            cancellationToken);
        if (exists)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Email), "Bu e-posta ile üyelik zaten var.")]);
        }

        var now = _time.GetUtcNow();
        var customer = new StorefrontCustomer
        {
            CompanyId = companyId,
            FullName = request.FullName.Trim(),
            Email = email,
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            PasswordHash = _passwords.Hash(request.Password),
            CreatedAt = now
        };
        _context.StorefrontCustomers.Add(customer);
        await _context.SaveChangesAsync(cancellationToken);

        return new StorefrontAuthDto
        {
            AccessToken = _session.Protect(customer.Id, now.AddDays(30)),
            CustomerId = customer.Id,
            FullName = customer.FullName,
            Email = customer.Email
        };
    }
}
