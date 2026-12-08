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
    private readonly TimeProvider _timeProvider;

    public RecordCustomerCollectionCommandHandler(IApplicationDbContext context, TimeProvider timeProvider)
    {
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

        _context.CustomerLedgerEntries.Add(new CustomerLedgerEntry
        {
            CompanyId = companyId,
            CustomerId = customer.Id,
            EntryType = CustomerLedgerEntryType.Collection,
            TransactionDate = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime),
            Amount = -request.Amount,
            PaymentMethod = request.PaymentMethod,
            DocumentNo = await NumberSeriesBook.NextAsync(_context, companyId, "Collection", cancellationToken),
            Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim()
        });

        await _context.SaveChangesAsync(cancellationToken);

        return new CustomerBalanceDto { Balance = balance - request.Amount };
    }
}
