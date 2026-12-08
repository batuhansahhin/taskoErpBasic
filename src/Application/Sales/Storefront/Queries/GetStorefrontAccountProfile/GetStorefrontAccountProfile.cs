using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;

namespace Tasko.Application.Sales.Storefront.Queries.GetStorefrontAccountProfile;

public record GetStorefrontAccountProfileQuery(int CustomerId) : IRequest<StorefrontAccountProfileDto>;

public class StorefrontAccountProfileDto
{
    public int Id { get; init; }

    public string FullName { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public string? Phone { get; init; }

    public string? TaxId { get; init; }

    public string? TaxOffice { get; init; }

    public string? CompanyTitle { get; init; }

    public bool IsCorporate { get; init; }
}

public class GetStorefrontAccountProfileQueryHandler : IRequestHandler<GetStorefrontAccountProfileQuery, StorefrontAccountProfileDto>
{
    private readonly IApplicationDbContext _context;

    public GetStorefrontAccountProfileQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<StorefrontAccountProfileDto> Handle(GetStorefrontAccountProfileQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var customer = await _context.StorefrontCustomers.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == request.CustomerId && item.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.CustomerId, customer);

        return new StorefrontAccountProfileDto
        {
            Id = customer.Id,
            FullName = customer.FullName,
            Email = customer.Email,
            Phone = customer.Phone,
            TaxId = customer.TaxId,
            TaxOffice = customer.TaxOffice,
            CompanyTitle = customer.CompanyTitle,
            IsCorporate = !string.IsNullOrWhiteSpace(customer.CompanyTitle) || !string.IsNullOrWhiteSpace(customer.TaxId)
        };
    }
}
