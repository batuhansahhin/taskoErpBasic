using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Numbering;
using Tasko.Application.Parties;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Parties.Customers.Commands.RecordCustomerCollection;

[Authorize(Roles = RoleSets.PartiesWrite)]
public record RecordCustomerCollectionCommand : IRequest<CustomerBalanceDto>
{
    public int CustomerId { get; init; }

    public decimal Amount { get; init; }

    public PaymentMethod PaymentMethod { get; init; }

    public string? Note { get; init; }
}

public class RecordCustomerCollectionCommandHandler : IRequestHandler<RecordCustomerCollectionCommand, CustomerBalanceDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IPartyLedgerService _ledger;
    private readonly TimeProvider _timeProvider;

    public RecordCustomerCollectionCommandHandler(IApplicationDbContext context, TimeProvider timeProvider, IPartyLedgerService ledger)
    {
        _ledger = ledger;
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<CustomerBalanceDto> Handle(RecordCustomerCollectionCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var customer = await _context.Customers
            .SingleOrDefaultAsync(card => card.Id == request.CustomerId && card.CompanyId == companyId, cancellationToken);

        if (customer is null)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.CustomerId), "Müşteri bulunamadı.")]);
        }

        var balance = await CustomerBalances.OfAsync(_context, companyId, customer.Id, cancellationToken);
        if (balance <= 0)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Amount), "Güncel borç yok.")]);
        }

        if (request.Amount > balance)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Amount), "Tahsilat güncel borçtan büyük olamaz.")]);
        }

        _ledger.RecordCustomer(
            companyId, customer.Id, CustomerLedgerEntryType.Collection,
            DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime), request.Amount,
            new PartyLedgerReference(
                await NumberSeriesBook.NextAsync(_context, companyId, "Collection", cancellationToken),
                PaymentMethod: request.PaymentMethod,
                Note: request.Note));

        await _context.SaveChangesAsync(cancellationToken);

        return new CustomerBalanceDto { Balance = balance - request.Amount };
    }
}
