using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Numbering;
using Tasko.Application.Parties;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Parties.Customers.Commands.RecordCustomerOpeningBalance;

[Authorize(Roles = RoleSets.PartiesWrite)]
public record RecordCustomerOpeningBalanceCommand : IRequest<CustomerBalanceDto>
{
    public int CustomerId { get; init; }

    public decimal Amount { get; init; }

    public string? Note { get; init; }
}

public class RecordCustomerOpeningBalanceCommandHandler : IRequestHandler<RecordCustomerOpeningBalanceCommand, CustomerBalanceDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IPartyLedgerService _ledger;
    private readonly TimeProvider _timeProvider;

    public RecordCustomerOpeningBalanceCommandHandler(IApplicationDbContext context, TimeProvider timeProvider, IPartyLedgerService ledger)
    {
        _ledger = ledger;
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<CustomerBalanceDto> Handle(RecordCustomerOpeningBalanceCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var customer = await _context.Customers
            .SingleOrDefaultAsync(card => card.Id == request.CustomerId && card.CompanyId == companyId, cancellationToken);

        if (customer is null)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.CustomerId), "Müşteri bulunamadı.")]);
        }

        var balance = await CustomerBalances.OfAsync(_context, companyId, customer.Id, cancellationToken);
        _ledger.RecordCustomer(
            companyId, customer.Id, CustomerLedgerEntryType.OpeningBalance,
            DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime), request.Amount,
            new PartyLedgerReference(
                await NumberSeriesBook.NextAsync(_context, companyId, "OpeningBalance", cancellationToken),
                Note: request.Note));

        await _context.SaveChangesAsync(cancellationToken);

        return new CustomerBalanceDto { Balance = balance + request.Amount };
    }
}
