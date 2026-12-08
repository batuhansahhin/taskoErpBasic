using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Finance.CashCloses.Queries.GetCashClose;

namespace Tasko.Application.Finance.CashCloses.Queries.GetCashCloseHistory;

[Authorize(Roles = RoleSets.Finance)]
public record GetCashCloseHistoryQuery(DateOnly? From, DateOnly? To) : IRequest<IReadOnlyList<CashCloseDto>>;

public class GetCashCloseHistoryQueryValidator : AbstractValidator<GetCashCloseHistoryQuery>
{
    public GetCashCloseHistoryQueryValidator()
    {
        RuleFor(query => query).Must(query => query.From is null || query.To is null || query.From <= query.To)
            .WithMessage("Başlangıç tarihi bitişten sonra olamaz.");
    }
}

public class GetCashCloseHistoryQueryHandler : IRequestHandler<GetCashCloseHistoryQuery, IReadOnlyList<CashCloseDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;

    public GetCashCloseHistoryQueryHandler(IApplicationDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<CashCloseDto>> Handle(GetCashCloseHistoryQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        var from = request.From ?? today.AddDays(-30);
        var to = request.To ?? today;

        var rows = await _context.CashCloses.AsNoTracking()
            .Where(item => item.CompanyId == companyId && item.BusinessDate >= from && item.BusinessDate <= to)
            .OrderByDescending(item => item.BusinessDate)
            .Select(item => new CashCloseDto
            {
                BusinessDate = item.BusinessDate,
                PosCash = item.PosCash,
                CollectionCash = item.CollectionCash,
                ExpectedCash = item.PosCash + item.CollectionCash,
                CardTotal = item.CardTotal,
                CountedCash = item.CountedCash,
                Difference = item.Difference,
                Closed = true
            })
            .ToListAsync(cancellationToken);

        return rows;
    }
}
