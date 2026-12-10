using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Finance.FinanceDocuments;
using Tasko.Application.Numbering;
using Tasko.Application.Parties;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Finance;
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
    private readonly IFinancePostingService _posting;
    private readonly TimeProvider _timeProvider;

    public RecordCustomerOpeningBalanceCommandHandler(IApplicationDbContext context, TimeProvider timeProvider, IFinancePostingService posting)
    {
        _posting = posting;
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
        await QuickFinanceDocument.CreateAndPostAsync(
            _context, _posting, companyId, FinanceDocumentType.Opening,
            DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime), request.Note,
            [
                new FinanceDocumentLineInput
                {
                    AccountKind = FinanceAccountKind.Customer, AccountId = customer.Id, Side = FinanceSide.Debit, Amount = request.Amount, Note = request.Note
                }
            ],
            null, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        return new CustomerBalanceDto { Balance = balance + request.Amount };
    }
}
