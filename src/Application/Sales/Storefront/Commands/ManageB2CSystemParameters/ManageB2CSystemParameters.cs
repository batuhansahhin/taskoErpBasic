using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Sales.Storefront.Commands.ManageB2CSystemParameters;

[Authorize(Roles = RoleSets.Channels)]
public record GetB2CSystemParametersQuery : IRequest<B2CSystemParametersDto>;

[Authorize(Roles = RoleSets.Channels)]
public record UpdateB2CSystemParametersCommand : IRequest<B2CSystemParametersDto>
{
    public bool UnpublishWhenOutOfStock { get; init; }

    public bool HideUncategorizedProducts { get; init; } = true;

    public bool AutoCreateListingForNewProducts { get; init; }

    public bool UseStorePriceWhenB2CPriceZero { get; init; } = true;

    public bool AllowCustomerCancelBeforeShipment { get; init; } = true;

    public int SafetyStockBuffer { get; init; }

    public int UnpaidWireTransferCancelHours { get; init; }

    /// <summary>Vitrinin herkese açık adresi (https://...); e-arşiv internet satışı faturasına yazılır.</summary>
    public string? StorefrontUrl { get; init; }
}

public class B2CSystemParametersDto
{
    public bool UnpublishWhenOutOfStock { get; init; }

    public bool HideUncategorizedProducts { get; init; }

    public bool AutoCreateListingForNewProducts { get; init; }

    public bool UseStorePriceWhenB2CPriceZero { get; init; }

    public bool AllowCustomerCancelBeforeShipment { get; init; }

    public int SafetyStockBuffer { get; init; }

    public int UnpaidWireTransferCancelHours { get; init; }

    public string? StorefrontUrl { get; init; }

    public DateTimeOffset UpdatedAt { get; init; }
}

public class UpdateB2CSystemParametersCommandValidator : AbstractValidator<UpdateB2CSystemParametersCommand>
{
    public UpdateB2CSystemParametersCommandValidator()
    {
        RuleFor(command => command.SafetyStockBuffer).GreaterThanOrEqualTo(0);
        RuleFor(command => command.UnpaidWireTransferCancelHours).GreaterThanOrEqualTo(0);
        RuleFor(command => command.StorefrontUrl).MaximumLength(200)
            .Must(value => string.IsNullOrWhiteSpace(value)
                || (Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"))
            .WithMessage("Vitrin web adresi http(s) ile başlayan tam adres olmalı (en çok 200 karakter).");
    }
}

public class GetB2CSystemParametersQueryHandler : IRequestHandler<GetB2CSystemParametersQuery, B2CSystemParametersDto>
{
    private readonly IApplicationDbContext _context;

    public GetB2CSystemParametersQueryHandler(IApplicationDbContext context) => _context = context;

    public async Task<B2CSystemParametersDto> Handle(GetB2CSystemParametersQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        await B2CIsolatedStore.EnsureSeededAsync(_context, companyId, cancellationToken);
        var config = await B2CIsolatedStore.GetOrCreateConfigAsync(_context, companyId, cancellationToken);
        return Map(config);
    }

    internal static B2CSystemParametersDto Map(Domain.Entities.B2CIntegrationConfig config) => new()
    {
        UnpublishWhenOutOfStock = config.UnpublishWhenOutOfStock,
        HideUncategorizedProducts = config.HideUncategorizedProducts,
        AutoCreateListingForNewProducts = config.AutoCreateListingForNewProducts,
        UseStorePriceWhenB2CPriceZero = config.UseStorePriceWhenB2CPriceZero,
        AllowCustomerCancelBeforeShipment = config.AllowCustomerCancelBeforeShipment,
        SafetyStockBuffer = config.SafetyStockBuffer,
        UnpaidWireTransferCancelHours = config.UnpaidWireTransferCancelHours,
        StorefrontUrl = config.StorefrontUrl,
        UpdatedAt = config.UpdatedAt
    };
}

public class UpdateB2CSystemParametersCommandHandler : IRequestHandler<UpdateB2CSystemParametersCommand, B2CSystemParametersDto>
{
    private readonly IApplicationDbContext _context;

    public UpdateB2CSystemParametersCommandHandler(IApplicationDbContext context) => _context = context;

    public async Task<B2CSystemParametersDto> Handle(UpdateB2CSystemParametersCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var config = await B2CIsolatedStore.GetOrCreateConfigAsync(_context, companyId, cancellationToken);
        config.UnpublishWhenOutOfStock = request.UnpublishWhenOutOfStock;
        config.HideUncategorizedProducts = request.HideUncategorizedProducts;
        config.AutoCreateListingForNewProducts = request.AutoCreateListingForNewProducts;
        config.UseStorePriceWhenB2CPriceZero = request.UseStorePriceWhenB2CPriceZero;
        config.AllowCustomerCancelBeforeShipment = request.AllowCustomerCancelBeforeShipment;
        config.SafetyStockBuffer = request.SafetyStockBuffer;
        config.UnpaidWireTransferCancelHours = request.UnpaidWireTransferCancelHours;
        config.StorefrontUrl = string.IsNullOrWhiteSpace(request.StorefrontUrl) ? null : request.StorefrontUrl.Trim();
        config.UpdatedAt = DateTimeOffset.UtcNow;

        var company = await _context.Companies.SingleAsync(item => item.Id == companyId, cancellationToken);
        company.HideUncategorizedProducts = request.HideUncategorizedProducts;
        company.SafetyStockBuffer = request.SafetyStockBuffer;

        await _context.SaveChangesAsync(cancellationToken);
        await B2CIsolatedStore.WriteLogAsync(
            _context, companyId, B2CIsolatedStore.SourcePanel, "UpdateSystemParameters", 1, true,
            $"UnpublishWhenOutOfStock={request.UnpublishWhenOutOfStock}", cancellationToken);
        return GetB2CSystemParametersQueryHandler.Map(config);
    }
}
