using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;

namespace Tasko.Application.Sales.Storefront.Queries.GetStorefrontShipping;

public record GetStorefrontShippingQuery : IRequest<StorefrontShippingDto>;

public class StorefrontShippingDto
{
    public decimal ShippingFee { get; init; }

    public decimal FreeShippingThreshold { get; init; }

    /// <summary>Checkout'ta "Mağazadan Teslim" seçeneği açık mı (kargo ücreti alınmaz).</summary>
    public bool StorePickupEnabled { get; init; }

    /// <summary>Mağazadan teslim adresi (firma iletişim adresi).</summary>
    public string? StorePickupAddress { get; init; }
}

public class GetStorefrontShippingQueryHandler : IRequestHandler<GetStorefrontShippingQuery, StorefrontShippingDto>
{
    private readonly IApplicationDbContext _context;

    public GetStorefrontShippingQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<StorefrontShippingDto> Handle(GetStorefrontShippingQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var company = await _context.Companies.AsNoTracking().SingleAsync(item => item.Id == companyId, cancellationToken);
        return new StorefrontShippingDto
        {
            ShippingFee = company.B2CShippingFee,
            FreeShippingThreshold = company.B2CFreeShippingThreshold,
            StorePickupEnabled = company.B2CStorePickupEnabled,
            StorePickupAddress = company.B2CStorePickupEnabled ? company.ContactAddress : null
        };
    }
}
