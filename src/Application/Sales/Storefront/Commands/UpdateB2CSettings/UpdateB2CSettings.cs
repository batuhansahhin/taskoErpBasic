using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Sales.Storefront.Commands.UpdateB2CSettings;

[Authorize(Roles = RoleSets.Channels)]
public record UpdateB2CSettingsCommand : IRequest<B2CSettingsDto>
{
    public bool HideUncategorizedProducts { get; init; } = true;

    public bool HideOutOfStockProducts { get; init; } = true;

    public int SafetyStockBuffer { get; init; }

    public string? StorefrontTitle { get; init; }

    public string? AnnouncementText { get; init; }

    public string? HeroBannerText { get; init; }

    public string? LogoUrl { get; init; }

    public string? PrimaryColor { get; init; }

    public string? ContactAddress { get; init; }

    public string? ContactPhone { get; init; }

    public string? ContactEmail { get; init; }

    public string? TaxOffice { get; init; }

    public string? AboutText { get; init; }

    public string? DeliveryReturnsText { get; init; }

    public string? DistanceSalesText { get; init; }

    public string? KvkkText { get; init; }

    public decimal B2CShippingFee { get; init; }

    public decimal B2CFreeShippingThreshold { get; init; }

    public string? B2CBankAccountInfo { get; init; }
}

public class UpdateB2CSettingsCommandValidator : AbstractValidator<UpdateB2CSettingsCommand>
{
    public UpdateB2CSettingsCommandValidator()
    {
        RuleFor(command => command.SafetyStockBuffer).GreaterThanOrEqualTo(0).WithMessage("Tampon stok negatif olamaz.");
        RuleFor(command => command.StorefrontTitle).MaximumLength(120);
        RuleFor(command => command.AnnouncementText).MaximumLength(240);
        RuleFor(command => command.HeroBannerText).MaximumLength(300);
        RuleFor(command => command.LogoUrl).MaximumLength(500);
        RuleFor(command => command.PrimaryColor)
            .Matches("^#[0-9A-Fa-f]{6}$")
            .When(command => !string.IsNullOrWhiteSpace(command.PrimaryColor))
            .WithMessage("Tema rengi #RRGGBB formatında olmalı.");
        RuleFor(command => command.ContactAddress).MaximumLength(400);
        RuleFor(command => command.ContactPhone).MaximumLength(40);
        RuleFor(command => command.ContactEmail).MaximumLength(120);
        RuleFor(command => command.TaxOffice).MaximumLength(120);
        RuleFor(command => command.AboutText).MaximumLength(4000);
        RuleFor(command => command.DeliveryReturnsText).MaximumLength(4000);
        RuleFor(command => command.DistanceSalesText).MaximumLength(4000);
        RuleFor(command => command.KvkkText).MaximumLength(4000);
        RuleFor(command => command.B2CShippingFee).GreaterThanOrEqualTo(0).WithMessage("Kargo ücreti negatif olamaz.");
        RuleFor(command => command.B2CFreeShippingThreshold).GreaterThanOrEqualTo(0).WithMessage("Ücretsiz kargo limiti negatif olamaz.");
        RuleFor(command => command.B2CBankAccountInfo).MaximumLength(300);
    }
}

public class B2CSettingsDto
{
    public bool HideUncategorizedProducts { get; init; }

    public bool HideOutOfStockProducts { get; init; }

    public int SafetyStockBuffer { get; init; }

    public string? StorefrontTitle { get; init; }

    public string? AnnouncementText { get; init; }

    public string? HeroBannerText { get; init; }

    public string? LogoUrl { get; init; }

    public string? PrimaryColor { get; init; }

    public string? ContactAddress { get; init; }

    public string? ContactPhone { get; init; }

    public string? ContactEmail { get; init; }

    public string? TaxOffice { get; init; }

    public string? AboutText { get; init; }

    public string? DeliveryReturnsText { get; init; }

    public string? DistanceSalesText { get; init; }

    public string? KvkkText { get; init; }

    public decimal B2CShippingFee { get; init; }

    public decimal B2CFreeShippingThreshold { get; init; }

    public string? B2CBankAccountInfo { get; init; }
}

public class UpdateB2CSettingsCommandHandler : IRequestHandler<UpdateB2CSettingsCommand, B2CSettingsDto>
{
    private readonly IApplicationDbContext _context;

    public UpdateB2CSettingsCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<B2CSettingsDto> Handle(UpdateB2CSettingsCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var company = await _context.Companies.SingleAsync(item => item.Id == companyId, cancellationToken);
        company.HideUncategorizedProducts = request.HideUncategorizedProducts;
        company.HideOutOfStockProducts = request.HideOutOfStockProducts;
        company.SafetyStockBuffer = request.SafetyStockBuffer;
        var config = await B2CIsolatedStore.GetOrCreateConfigAsync(_context, companyId, cancellationToken);
        config.HideUncategorizedProducts = request.HideUncategorizedProducts;
        config.SafetyStockBuffer = request.SafetyStockBuffer;
        config.UpdatedAt = DateTimeOffset.UtcNow;
        company.StorefrontTitle = Blank(request.StorefrontTitle);
        company.AnnouncementText = Blank(request.AnnouncementText);
        company.HeroBannerText = Blank(request.HeroBannerText);
        company.LogoUrl = Blank(request.LogoUrl);
        company.PrimaryColor = Blank(request.PrimaryColor)?.ToUpperInvariant();
        company.ContactAddress = Blank(request.ContactAddress);
        company.ContactPhone = Blank(request.ContactPhone);
        company.ContactEmail = Blank(request.ContactEmail);
        company.TaxOffice = Blank(request.TaxOffice);
        company.AboutText = Blank(request.AboutText);
        company.DeliveryReturnsText = Blank(request.DeliveryReturnsText);
        company.DistanceSalesText = Blank(request.DistanceSalesText);
        company.KvkkText = Blank(request.KvkkText);
        company.B2CShippingFee = request.B2CShippingFee;
        company.B2CFreeShippingThreshold = request.B2CFreeShippingThreshold;
        company.B2CBankAccountInfo = Blank(request.B2CBankAccountInfo);
        await _context.SaveChangesAsync(cancellationToken);
        return B2CSettings.From(company);
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

[Authorize(Roles = RoleSets.Channels)]
public record GetB2CSettingsQuery : IRequest<B2CSettingsDto>;

public class GetB2CSettingsQueryHandler : IRequestHandler<GetB2CSettingsQuery, B2CSettingsDto>
{
    private readonly IApplicationDbContext _context;

    public GetB2CSettingsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<B2CSettingsDto> Handle(GetB2CSettingsQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var company = await _context.Companies.AsNoTracking().SingleAsync(item => item.Id == companyId, cancellationToken);
        return B2CSettings.From(company);
    }
}

internal static class B2CSettings
{
    public static B2CSettingsDto From(Domain.Entities.Company company)
    {
        return new B2CSettingsDto
        {
            HideUncategorizedProducts = company.HideUncategorizedProducts,
            HideOutOfStockProducts = company.HideOutOfStockProducts,
            SafetyStockBuffer = company.SafetyStockBuffer,
            StorefrontTitle = company.StorefrontTitle,
            AnnouncementText = company.AnnouncementText,
            HeroBannerText = company.HeroBannerText,
            LogoUrl = company.LogoUrl,
            PrimaryColor = company.PrimaryColor,
            ContactAddress = company.ContactAddress,
            ContactPhone = company.ContactPhone,
            ContactEmail = company.ContactEmail,
            TaxOffice = company.TaxOffice,
            AboutText = company.AboutText,
            DeliveryReturnsText = company.DeliveryReturnsText,
            DistanceSalesText = company.DistanceSalesText,
            KvkkText = company.KvkkText,
            B2CShippingFee = company.B2CShippingFee,
            B2CFreeShippingThreshold = company.B2CFreeShippingThreshold,
            B2CBankAccountInfo = company.B2CBankAccountInfo
        };
    }
}
