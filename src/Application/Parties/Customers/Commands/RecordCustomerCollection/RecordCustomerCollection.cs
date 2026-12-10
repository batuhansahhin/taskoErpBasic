using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Finance.FinanceDocuments;
using Tasko.Domain.Enums;
using Tasko.Domain.Finance;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Parties.Customers.Commands.RecordCustomerCollection;

/// <summary>
/// Müşteri tahsilatı. Kasa seçilirse tahsilat makbuzu, banka seçilirse gelen havale fişi oluşur ve işlenir:
/// kasa/banka borç, müşteri alacak.
/// </summary>
[Authorize(Roles = RoleSets.PartiesWrite)]
public record RecordCustomerCollectionCommand : IRequest<CustomerBalanceDto>
{
    public int CustomerId { get; init; }

    public decimal Amount { get; init; }

    public PaymentMethod PaymentMethod { get; init; }

    /// <summary>Paranın girdiği kasa; banka hesabıyla birlikte verilmez.</summary>
    public int? CashAccountId { get; init; }

    /// <summary>Paranın girdiği banka hesabı (kart ve havale tahsilatı); kasayla birlikte verilmez.</summary>
    public int? BankAccountId { get; init; }

    public string? Note { get; init; }
}

public class RecordCustomerCollectionCommandHandler : IRequestHandler<RecordCustomerCollectionCommand, CustomerBalanceDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IFinancePostingService _posting;
    private readonly TimeProvider _timeProvider;

    public RecordCustomerCollectionCommandHandler(IApplicationDbContext context, TimeProvider timeProvider, IFinancePostingService posting)
    {
        _context = context;
        _posting = posting;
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

        var type = request.CashAccountId is not null ? FinanceDocumentType.Collection : FinanceDocumentType.IncomingTransfer;
        await QuickFinanceDocument.CreateAndPostAsync(
            _context, _posting, companyId, type,
            DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime), request.Note,
            [
                QuickFinanceDocument.Header(request.CashAccountId, request.BankAccountId, FinanceSide.Debit, request.Amount),
                new FinanceDocumentLineInput
                {
                    AccountKind = FinanceAccountKind.Customer, AccountId = customer.Id, Side = FinanceSide.Credit, Amount = request.Amount, Note = request.Note
                }
            ],
            request.PaymentMethod, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        return new CustomerBalanceDto { Balance = balance - request.Amount };
    }
}
