using Tasko.Application.Common.Interfaces;

namespace Tasko.Application.Sales.Storefront.Queries.GetStorefrontAppearance;

public record GetStorefrontAppearanceQuery : IRequest<StorefrontAppearanceDto>;

public class StorefrontAppearanceDto
{
    public string Title { get; init; } = "Mağaza";

    public string? AnnouncementText { get; init; }

    public string? HeroBannerText { get; init; }

    public string? LogoUrl { get; init; }

    public string? PrimaryColor { get; init; }

    public string CompanyName { get; init; } = string.Empty;

    public string? TaxNumber { get; init; }

    public string? TaxOffice { get; init; }

    public string? ContactAddress { get; init; }

    public string? ContactPhone { get; init; }

    public string? ContactEmail { get; init; }

    public string? AboutText { get; init; }

    public string? DeliveryReturnsText { get; init; }

    public string? DistanceSalesText { get; init; }

    public string? KvkkText { get; init; }

    public decimal FreeShippingThreshold { get; init; }

    public string? BankAccountInfo { get; init; }
}

public class GetStorefrontAppearanceQueryHandler : IRequestHandler<GetStorefrontAppearanceQuery, StorefrontAppearanceDto>
{
    private readonly IApplicationDbContext _context;

    public GetStorefrontAppearanceQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<StorefrontAppearanceDto> Handle(GetStorefrontAppearanceQuery request, CancellationToken cancellationToken)
    {
        var company = await _context.Companies.AsNoTracking().OrderBy(item => item.Id).FirstOrDefaultAsync(cancellationToken);
        return new StorefrontAppearanceDto
        {
            Title = string.IsNullOrWhiteSpace(company?.StorefrontTitle) ? "Mağaza" : company.StorefrontTitle.Trim(),
            AnnouncementText = company?.AnnouncementText,
            HeroBannerText = company?.HeroBannerText,
            LogoUrl = company?.LogoUrl,
            PrimaryColor = company?.PrimaryColor,
            CompanyName = company?.Name ?? string.Empty,
            TaxNumber = company?.TaxNumber,
            TaxOffice = company?.TaxOffice,
            ContactAddress = company?.ContactAddress,
            ContactPhone = company?.ContactPhone,
            ContactEmail = company?.ContactEmail,
            AboutText = company?.AboutText,
            DeliveryReturnsText = company?.DeliveryReturnsText,
            DistanceSalesText = company?.DistanceSalesText,
            KvkkText = company?.KvkkText,
            FreeShippingThreshold = company?.B2CFreeShippingThreshold ?? 0m,
            BankAccountInfo = company?.B2CBankAccountInfo
        };
    }
}
