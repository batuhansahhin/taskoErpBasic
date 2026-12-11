using Tasko.Application.Sales.Marketplace;
using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Finance.EArchive.Commands.SaveEArchiveCredential;

[Authorize(Roles = RoleSets.Finance)]
public record SaveEArchiveCredentialCommand : IRequest
{
    public EArchiveProvider Provider { get; init; }

    public string BaseUrl { get; init; } = string.Empty;

    public string ApiKey { get; init; } = string.Empty;

    public string ApiSecret { get; init; } = string.Empty;

    public string CompanyOrSupplierId { get; init; } = string.Empty;
}

public class SaveEArchiveCredentialCommandValidator : AbstractValidator<SaveEArchiveCredentialCommand>
{
    public SaveEArchiveCredentialCommandValidator()
    {
        RuleFor(command => command.Provider).IsInEnum().WithMessage("Sağlayıcı seçin.");
        RuleFor(command => command.BaseUrl).NotEmpty().WithMessage("Base URL zorunludur.").MaximumLength(300);
        RuleFor(command => command.BaseUrl)
            .Must(value => Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
            .When(command => !string.IsNullOrWhiteSpace(command.BaseUrl))
            .WithMessage("Base URL https:// ile başlayan tam adres olmalı.");
        RuleFor(command => command.ApiKey).NotEmpty().WithMessage("API key zorunludur.").MaximumLength(200);
        RuleFor(command => command.ApiSecret).NotEmpty().WithMessage("API secret zorunludur.").MaximumLength(200);
        RuleFor(command => command.CompanyOrSupplierId).NotEmpty().WithMessage("Firma / satıcı no zorunludur.").MaximumLength(80);
    }
}

public class SaveEArchiveCredentialCommandHandler : IRequestHandler<SaveEArchiveCredentialCommand>
{
    private readonly IApplicationDbContext _context;

    private readonly ISecretProtector _secrets;

    private readonly IEArchiveProviderCatalog _catalog;

    public SaveEArchiveCredentialCommandHandler(IApplicationDbContext context, ISecretProtector secrets, IEArchiveProviderCatalog catalog)
    {
        _catalog = catalog;
        _secrets = secrets;
        _context = context;
    }

    public async Task Handle(SaveEArchiveCredentialCommand request, CancellationToken cancellationToken)
    {
        if (!_catalog.Automatic.Contains(request.Provider))
        {
            throw new Tasko.Application.Common.Exceptions.ValidationException(
                [new FluentValidation.Results.ValidationFailure(nameof(request.Provider), EArchiveDocuments.UnverifiedProvider)]);
        }

        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var existing = await _context.EArchiveCredentials
            .SingleOrDefaultAsync(item => item.CompanyId == companyId && item.Provider == request.Provider, cancellationToken);

        if (existing is null)
        {
            existing = new EArchiveCredential { CompanyId = companyId, Provider = request.Provider };
            _context.EArchiveCredentials.Add(existing);
        }

        existing.BaseUrl = request.BaseUrl.Trim();
        // Sırlar şifreli saklanır; ekrandan maskeli geri gelen değer mevcut kaydı korur.
        if (!MarketplaceSecrets.Unchanged(request.ApiKey, _secrets.Unprotect(existing.ApiKey)))
        {
            existing.ApiKey = _secrets.Protect(request.ApiKey.Trim());
        }

        if (!MarketplaceSecrets.Unchanged(request.ApiSecret, _secrets.Unprotect(existing.ApiSecret)))
        {
            existing.ApiSecret = _secrets.Protect(request.ApiSecret.Trim());
        }
        existing.CompanyOrSupplierId = request.CompanyOrSupplierId.Trim();
        await _context.SaveChangesAsync(cancellationToken);
    }
}
