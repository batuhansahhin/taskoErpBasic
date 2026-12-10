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

namespace Tasko.Application.Parties.Suppliers.Commands.RecordSupplierOpeningBalance;

[Authorize(Roles = RoleSets.PartiesWrite)]
public record RecordSupplierOpeningBalanceCommand : IRequest<SupplierBalanceDto>
{
    public int SupplierId { get; init; }

    public decimal Amount { get; init; }

    public string? Note { get; init; }
}

public class RecordSupplierOpeningBalanceCommandValidator : AbstractValidator<RecordSupplierOpeningBalanceCommand>
{
    public RecordSupplierOpeningBalanceCommandValidator()
    {
        RuleFor(v => v.SupplierId).GreaterThan(0).WithMessage("Tedarikçi seçin.");
        RuleFor(v => v.Amount).GreaterThan(0).WithMessage("Devir tutarı sıfırdan büyük olmalı.");
        RuleFor(v => v.Note).MaximumLength(500);
    }
}

public class RecordSupplierOpeningBalanceCommandHandler : IRequestHandler<RecordSupplierOpeningBalanceCommand, SupplierBalanceDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IFinancePostingService _posting;
    private readonly TimeProvider _timeProvider;

    public RecordSupplierOpeningBalanceCommandHandler(IApplicationDbContext context, TimeProvider timeProvider, IFinancePostingService posting)
    {
        _posting = posting;
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<SupplierBalanceDto> Handle(RecordSupplierOpeningBalanceCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var supplier = await _context.Suppliers
            .SingleOrDefaultAsync(card => card.Id == request.SupplierId && card.CompanyId == companyId, cancellationToken);
        if (supplier is null)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.SupplierId), "Tedarikçi bulunamadı.")]);
        }

        var balance = await SupplierBalances.OfAsync(_context, companyId, supplier.Id, cancellationToken);
        await QuickFinanceDocument.CreateAndPostAsync(
            _context, _posting, companyId, FinanceDocumentType.Opening,
            DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime), request.Note,
            [
                new FinanceDocumentLineInput
                {
                    AccountKind = FinanceAccountKind.Supplier, AccountId = supplier.Id, Side = FinanceSide.Credit, Amount = request.Amount, Note = request.Note
                }
            ],
            null, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        return new SupplierBalanceDto { Balance = balance + request.Amount };
    }
}
