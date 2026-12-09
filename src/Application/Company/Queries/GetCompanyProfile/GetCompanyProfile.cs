using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Numbering;

namespace Tasko.Application.Numbering.Queries.GetCompanyProfile;

[Authorize(Roles = RoleSets.Admin)]
public record GetCompanyProfileQuery : IRequest<CompanyProfileDto>;

public class CompanySeriesDto
{
    public string Key { get; init; } = string.Empty;

    public string Title { get; init; } = string.Empty;

    public string Prefix { get; init; } = string.Empty;

    public int Digits { get; init; }

    public string NextNumber { get; init; } = string.Empty;
}

public class CompanyProfileDto
{
    public string Name { get; init; } = string.Empty;

    public string? TaxNumber { get; init; }

    public int QuantityPrecision { get; init; }

    public int PricePrecision { get; init; }

    public bool PricesExcludeVat { get; init; }

    public decimal B2CShippingFee { get; init; }

    public decimal B2CFreeShippingThreshold { get; init; }

    public string? B2CBankAccountInfo { get; init; }

    public IReadOnlyList<CompanySeriesDto> Series { get; init; } = [];
}

public class GetCompanyProfileQueryHandler : IRequestHandler<GetCompanyProfileQuery, CompanyProfileDto>
{
    private readonly IApplicationDbContext _context;

    public GetCompanyProfileQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<CompanyProfileDto> Handle(GetCompanyProfileQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        await NumberSeriesBook.EnsureAsync(_context, companyId, cancellationToken);
        var company = await _context.Companies.AsNoTracking().SingleAsync(item => item.Id == companyId, cancellationToken);
        var series = await _context.NumberSeries
            .AsNoTracking()
            .Where(item => item.CompanyId == companyId)
            .OrderBy(item => item.Id)
            .ToListAsync(cancellationToken);
        var rows = new List<CompanySeriesDto>();
        foreach (var item in series)
        {
            rows.Add(new CompanySeriesDto
            {
                Key = item.Key,
                Title = item.Title,
                Prefix = item.Prefix,
                Digits = item.Digits,
                NextNumber = await NumberSeriesBook.PeekAsync(_context, companyId, item.Key, cancellationToken)
            });
        }

        return new CompanyProfileDto
        {
            Name = company.Name,
            TaxNumber = company.TaxNumber,
            QuantityPrecision = company.QuantityPrecision,
            PricePrecision = company.PricePrecision,
            PricesExcludeVat = company.PricesExcludeVat,
            B2CShippingFee = company.B2CShippingFee,
            B2CFreeShippingThreshold = company.B2CFreeShippingThreshold,
            B2CBankAccountInfo = company.B2CBankAccountInfo,
            Series = rows
        };
    }
}
