using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;

namespace Tasko.Application.Finance.CashCloses.Queries.GetCashClose;

[Authorize(Roles = RoleSets.Finance)]
public record GetCashCloseQuery(DateOnly? Date) : IRequest<CashCloseDto>;

public class CashCloseDto
{
    public DateOnly BusinessDate { get; init; }

    public decimal PosCash { get; init; }

    public decimal CollectionCash { get; init; }

    public decimal ExpectedCash { get; init; }

    public decimal CardTotal { get; init; }

    public decimal? CountedCash { get; init; }

    public decimal? Difference { get; init; }

    public bool Closed { get; init; }
}

public class GetCashCloseQueryHandler : IRequestHandler<GetCashCloseQuery, CashCloseDto>
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;

    public GetCashCloseQueryHandler(IApplicationDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<CashCloseDto> Handle(GetCashCloseQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var date = request.Date ?? DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        var figures = await CashCloseMath.ReadAsync(_context, companyId, date, cancellationToken);
        var saved = await _context.CashCloses
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.CompanyId == companyId && item.BusinessDate == date, cancellationToken);
        return new CashCloseDto
        {
            BusinessDate = date,
            PosCash = figures.PosCash,
            CollectionCash = figures.CollectionCash,
            ExpectedCash = figures.ExpectedCash,
            CardTotal = figures.CardTotal,
            CountedCash = saved?.CountedCash,
            Difference = saved?.Difference,
            Closed = saved is not null
        };
    }
}
