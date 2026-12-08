using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Sales.Storefront.Commands.RegisterStorefrontCustomer;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Storefront.Commands.LoginStorefrontCustomer;

public record LoginStorefrontCustomerCommand : IRequest<StorefrontAuthDto>
{
    public string Email { get; init; } = string.Empty;

    public string Password { get; init; } = string.Empty;
}

public class LoginStorefrontCustomerCommandValidator : AbstractValidator<LoginStorefrontCustomerCommand>
{
    public LoginStorefrontCustomerCommandValidator()
    {
        RuleFor(command => command.Email).NotEmpty().EmailAddress().MaximumLength(200);
        RuleFor(command => command.Password).NotEmpty().MaximumLength(100);
    }
}

public class LoginStorefrontCustomerCommandHandler : IRequestHandler<LoginStorefrontCustomerCommand, StorefrontAuthDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IDealerPasswordHasher _passwords;
    private readonly IStorefrontCustomerSession _session;
    private readonly TimeProvider _time;

    public LoginStorefrontCustomerCommandHandler(
        IApplicationDbContext context,
        IDealerPasswordHasher passwords,
        IStorefrontCustomerSession session,
        TimeProvider time)
    {
        _context = context;
        _passwords = passwords;
        _session = session;
        _time = time;
    }

    public async Task<StorefrontAuthDto> Handle(LoginStorefrontCustomerCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var email = request.Email.Trim().ToLowerInvariant();
        var customer = await _context.StorefrontCustomers
            .SingleOrDefaultAsync(item => item.CompanyId == companyId && item.Email == email, cancellationToken);
        if (customer is null || !_passwords.Verify(customer.PasswordHash, request.Password))
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Password), "E-posta veya şifre hatalı.")]);
        }

        return new StorefrontAuthDto
        {
            AccessToken = _session.Protect(customer.Id, _time.GetUtcNow().AddDays(30)),
            CustomerId = customer.Id,
            FullName = customer.FullName,
            Email = customer.Email
        };
    }
}
