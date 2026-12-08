using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Finance.CashCloses.Queries.GetCashClose;
using Tasko.Domain.Entities;

namespace Tasko.Application.Finance.CashCloses.Commands.CloseCashDay;

[Authorize(Roles = RoleSets.Finance)]
public record CloseCashDayCommand : IRequest<CashCloseDto>
{
    public DateOnly? BusinessDate { get; init; }

    public decimal CountedCash { get; init; }
}

public class CloseCashDayCommandValidator : AbstractValidator<CloseCashDayCommand>
{
    public CloseCashDayCommandValidator()
    {
        RuleFor(command => command.CountedCash)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Sayılan nakit negatif olamaz.");
    }
}

public class CloseCashDayCommandHandler : IRequestHandler<CloseCashDayCommand, CashCloseDto>
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;

    public CloseCashDayCommandHandler(IApplicationDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<CashCloseDto> Handle(CloseCashDayCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var date = request.BusinessDate ?? DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        var figures = await CashCloseMath.ReadAsync(_context, companyId, date, cancellationToken);
        var close = await _context.CashCloses
            .SingleOrDefaultAsync(item => item.CompanyId == companyId && item.BusinessDate == date, cancellationToken);
        if (close is null)
        {
            close = new CashClose { CompanyId = companyId, BusinessDate = date };
            _context.CashCloses.Add(close);
        }

        close.PosCash = figures.PosCash;
        close.CollectionCash = figures.CollectionCash;
        close.CardTotal = figures.CardTotal;
        close.CountedCash = request.CountedCash;
        close.Difference = request.CountedCash - figures.ExpectedCash;
        await _context.SaveChangesAsync(cancellationToken);
        return new CashCloseDto
        {
            BusinessDate = date,
            PosCash = figures.PosCash,
            CollectionCash = figures.CollectionCash,
            ExpectedCash = figures.ExpectedCash,
            CardTotal = figures.CardTotal,
            CountedCash = close.CountedCash,
            Difference = close.Difference,
            Closed = true
        };
    }
}
