using Tasko.Application.Common.Interfaces;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.B2B.Commands.LoginB2B;

public record LoginB2BCommand : IRequest<B2BLoginDto>
{
    public string DealerLoginCode { get; init; } = string.Empty;

    public string Password { get; init; } = string.Empty;
}

public class B2BLoginDto
{
    public string SessionKey { get; init; } = string.Empty;

    public int CustomerId { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string DealerLoginCode { get; init; } = string.Empty;
}

public class LoginB2BCommandValidator : AbstractValidator<LoginB2BCommand>
{
    public LoginB2BCommandValidator()
    {
        RuleFor(command => command.DealerLoginCode).NotEmpty().MaximumLength(50).WithMessage("Giriş kodu zorunludur.");
        RuleFor(command => command.Password).NotEmpty().WithMessage("Şifre zorunludur.");
    }
}

public class LoginB2BCommandHandler : IRequestHandler<LoginB2BCommand, B2BLoginDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IDealerPasswordHasher _passwords;
    private readonly IDealerSession _session;
    private readonly TimeProvider _timeProvider;

    public LoginB2BCommandHandler(
        IApplicationDbContext context,
        IDealerPasswordHasher passwords,
        IDealerSession session,
        TimeProvider timeProvider)
    {
        _context = context;
        _passwords = passwords;
        _session = session;
        _timeProvider = timeProvider;
    }

    public async Task<B2BLoginDto> Handle(LoginB2BCommand request, CancellationToken cancellationToken)
    {
        var code = request.DealerLoginCode.Trim();
        var customer = await _context.Customers
            .SingleOrDefaultAsync(item => item.IsB2BDealer && item.DealerLoginCode == code, cancellationToken);
        if (customer is null
            || string.IsNullOrWhiteSpace(customer.DealerPasswordHash)
            || !_passwords.Verify(customer.DealerPasswordHash, request.Password))
        {
            throw new ValidationException([new ValidationFailure(nameof(request.DealerLoginCode), "Giriş kodu veya şifre hatalı.")]);
        }

        var expires = _timeProvider.GetUtcNow().AddHours(12);
        return new B2BLoginDto
        {
            SessionKey = _session.Protect(customer.Id, expires),
            CustomerId = customer.Id,
            Code = customer.Code,
            Name = customer.Name,
            DealerLoginCode = customer.DealerLoginCode ?? code
        };
    }
}
