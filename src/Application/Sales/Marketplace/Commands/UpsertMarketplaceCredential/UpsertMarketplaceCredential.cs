using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Sales.Marketplace;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Marketplace.Commands.UpsertMarketplaceCredential;

[Authorize(Roles = RoleSets.Channels)]
public record UpsertMarketplaceCredentialCommand : IRequest<int>
{
    public int Id { get; init; }

    public SalesChannel Channel { get; init; }

    public string StoreName { get; init; } = string.Empty;

    public string SupplierOrMerchantId { get; init; } = string.Empty;

    public string ApiKey { get; init; } = string.Empty;

    public string? ApiSecret { get; init; }

    public bool IsActive { get; init; }

    public bool IsSandbox { get; init; }

    public int SyncIntervalMinutes { get; init; }
}

public class UpsertMarketplaceCredentialCommandValidator : AbstractValidator<UpsertMarketplaceCredentialCommand>
{
    public UpsertMarketplaceCredentialCommandValidator()
    {
        RuleFor(command => command.Channel)
            .Must(channel => channel is SalesChannel.Trendyol or SalesChannel.Hepsiburada or SalesChannel.Ciceksepeti)
            .WithMessage("Kanal pazaryeri olmalı.");
        RuleFor(command => command.StoreName)
            .NotEmpty()
            .WithMessage("Mağaza adı zorunludur.")
            .MaximumLength(120);
        RuleFor(command => command.SupplierOrMerchantId)
            .MaximumLength(64);
        RuleFor(command => command.SupplierOrMerchantId)
            .NotEmpty()
            .When(command => command.Channel is SalesChannel.Trendyol or SalesChannel.Hepsiburada)
            .WithMessage("Satıcı / mağaza numarası zorunludur.");
        RuleFor(command => command.ApiKey)
            .NotEmpty()
            .When(command => command.Channel is SalesChannel.Trendyol or SalesChannel.Ciceksepeti)
            .WithMessage("API anahtarı zorunludur.")
            .MaximumLength(256);
        RuleFor(command => command.ApiSecret).MaximumLength(256);
        RuleFor(command => command.SyncIntervalMinutes)
            .Must(minutes => minutes is 0 or 2 or 3 or 5 or 10 or 15)
            .WithMessage("Senkronizasyon sıklığı 2, 3, 5, 10 veya 15 dakika olmalı.");
    }
}

public class UpsertMarketplaceCredentialCommandHandler : IRequestHandler<UpsertMarketplaceCredentialCommand, int>
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;
    private readonly ISecretProtector _secrets;

    public UpsertMarketplaceCredentialCommandHandler(IApplicationDbContext context, TimeProvider timeProvider, ISecretProtector secrets)
    {
        _secrets = secrets;
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<int> Handle(UpsertMarketplaceCredentialCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        MarketplaceCredential? credential = null;
        if (request.Id > 0)
        {
            credential = await _context.MarketplaceCredentials
                .SingleOrDefaultAsync(item => item.CompanyId == companyId && item.Id == request.Id, cancellationToken);
            credential = Guard.Against.NotFound(request.Id, credential);
        }
        else if (request.Channel is SalesChannel.Trendyol or SalesChannel.Hepsiburada
            && string.IsNullOrWhiteSpace(request.ApiSecret))
        {
            var secretName = request.Channel == SalesChannel.Hepsiburada ? "Servis anahtarı zorunludur." : "API secret zorunludur.";
            throw new ValidationException([new ValidationFailure(nameof(request.ApiSecret), secretName)]);
        }

        var isNew = credential is null;
        credential ??= new MarketplaceCredential
        {
            CompanyId = companyId
        };
        if (isNew)
        {
            _context.MarketplaceCredentials.Add(credential);
        }

        var minutes = request.SyncIntervalMinutes is 2 or 3 or 5 or 10 or 15 ? request.SyncIntervalMinutes : 5;
        var intervalChanged = credential.SyncIntervalMinutes != minutes;

        credential.Channel = request.Channel;
        credential.StoreName = request.StoreName.Trim();
        credential.SupplierOrMerchantId = request.SupplierOrMerchantId.Trim();
        // Sırlar şifreli saklanır; ekrandan maskeli geri gelen değer mevcut kaydı korur.
        var incomingKey = request.ApiKey.Trim();
        if (isNew || incomingKey.Length == 0 || !MarketplaceSecrets.Unchanged(incomingKey, _secrets.Unprotect(credential.ApiKey)))
        {
            credential.ApiKey = _secrets.Protect(incomingKey);
        }

        if (isNew || !MarketplaceSecrets.Unchanged(request.ApiSecret, _secrets.Unprotect(credential.ApiSecret)))
        {
            credential.ApiSecret = _secrets.Protect(request.ApiSecret?.Trim() ?? string.Empty);
        }

        credential.IsActive = request.IsActive;
        credential.IsSandbox = request.IsSandbox;
        credential.SyncIntervalMinutes = minutes;
        if (isNew || intervalChanged || credential.NextSyncAt is null)
        {
            credential.NextSyncAt = _timeProvider.GetUtcNow().UtcDateTime;
        }

        credential.LastErrorMessage = null;
        await _context.SaveChangesAsync(cancellationToken);
        return credential.Id;
    }
}
