using Tasko.Application.Common.Security;
using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Sales.Storefront.Queries.GetStorefrontAccountProfile;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Storefront.Commands.UpdateStorefrontAccountProfile;

[PortalAuthorize(PortalAudience.StorefrontCustomer)]
public record UpdateStorefrontAccountProfileCommand : IRequest<StorefrontAccountProfileDto>
{
    public string FullName { get; init; } = string.Empty;

    public string? Phone { get; init; }

    public bool IsCorporate { get; init; }

    public string? TaxId { get; init; }

    public string? TaxOffice { get; init; }

    public string? CompanyTitle { get; init; }

    public string? CurrentPassword { get; init; }

    public string? NewPassword { get; init; }
}

public class UpdateStorefrontAccountProfileCommandValidator : AbstractValidator<UpdateStorefrontAccountProfileCommand>
{
    public UpdateStorefrontAccountProfileCommandValidator()
    {
        RuleFor(command => command.FullName).NotEmpty().MaximumLength(200);
        RuleFor(command => command.Phone).MaximumLength(32);
        RuleFor(command => command.TaxId).MaximumLength(20);
        RuleFor(command => command.TaxOffice).MaximumLength(80);
        RuleFor(command => command.CompanyTitle).MaximumLength(200);
        RuleFor(command => command.NewPassword).MaximumLength(100)
            .Must(value => string.IsNullOrWhiteSpace(value) || value.Length >= 6)
            .WithMessage("Yeni şifre en az 6 karakter olmalı.");
    }
}

public class UpdateStorefrontAccountProfileCommandHandler : IRequestHandler<UpdateStorefrontAccountProfileCommand, StorefrontAccountProfileDto>
{
    private readonly IPortalUser _portal;
    private readonly IApplicationDbContext _context;
    private readonly IPortalPasswordHasher _passwords;

    public UpdateStorefrontAccountProfileCommandHandler(IApplicationDbContext context, IPortalPasswordHasher passwords, IPortalUser portal)
    {
        _portal = portal;
        _context = context;
        _passwords = passwords;
    }

    public async Task<StorefrontAccountProfileDto> Handle(UpdateStorefrontAccountProfileCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var customer = await _context.StorefrontCustomers
            .SingleOrDefaultAsync(item => item.Id == _portal.StorefrontCustomerId && item.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(_portal.StorefrontCustomerId, customer);

        if (!string.IsNullOrWhiteSpace(request.NewPassword))
        {
            if (string.IsNullOrWhiteSpace(request.CurrentPassword) || !_passwords.Verify(customer.PasswordHash, request.CurrentPassword))
            {
                throw new ValidationException([new ValidationFailure(nameof(request.CurrentPassword), "Mevcut şifre hatalı.")]);
            }

            customer.PasswordHash = _passwords.Hash(request.NewPassword);
        }

        customer.FullName = request.FullName.Trim();
        customer.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
        if (request.IsCorporate)
        {
            customer.CompanyTitle = string.IsNullOrWhiteSpace(request.CompanyTitle) ? null : request.CompanyTitle.Trim();
            customer.TaxId = string.IsNullOrWhiteSpace(request.TaxId) ? null : request.TaxId.Trim();
            customer.TaxOffice = string.IsNullOrWhiteSpace(request.TaxOffice) ? null : request.TaxOffice.Trim();
        }
        else
        {
            customer.CompanyTitle = null;
            customer.TaxId = null;
            customer.TaxOffice = null;
        }

        await _context.SaveChangesAsync(cancellationToken);

        return new StorefrontAccountProfileDto
        {
            Id = customer.Id,
            FullName = customer.FullName,
            Email = customer.Email,
            Phone = customer.Phone,
            TaxId = customer.TaxId,
            TaxOffice = customer.TaxOffice,
            CompanyTitle = customer.CompanyTitle,
            IsCorporate = request.IsCorporate
        };
    }
}
