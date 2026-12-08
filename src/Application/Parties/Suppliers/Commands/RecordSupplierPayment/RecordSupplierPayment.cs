using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Numbering;
using Tasko.Application.Parties;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Parties.Suppliers.Commands.RecordSupplierPayment;

[Authorize(Roles = RoleSets.PartiesWrite)]
public record RecordSupplierPaymentCommand : IRequest<SupplierBalanceDto>
{
    public int SupplierId { get; init; }

    public decimal Amount { get; init; }

    public PaymentMethod PaymentMethod { get; init; }

    public string? Note { get; init; }
}

public class RecordSupplierPaymentCommandValidator : AbstractValidator<RecordSupplierPaymentCommand>
{
    public RecordSupplierPaymentCommandValidator()
    {
        RuleFor(v => v.SupplierId).GreaterThan(0).WithMessage("Tedarikçi seçin.");
        RuleFor(v => v.Amount).GreaterThan(0).WithMessage("Ödeme tutarı sıfırdan büyük olmalı.");
        RuleFor(v => v.PaymentMethod)
            .Must(method => method is PaymentMethod.Cash or PaymentMethod.Card)
            .WithMessage("Ödeme nakit veya kart olmalı.");
        RuleFor(v => v.Note).MaximumLength(500);
    }
}

public class RecordSupplierPaymentCommandHandler : IRequestHandler<RecordSupplierPaymentCommand, SupplierBalanceDto>
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;

    public RecordSupplierPaymentCommandHandler(IApplicationDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<SupplierBalanceDto> Handle(RecordSupplierPaymentCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var supplier = await _context.Suppliers
            .SingleOrDefaultAsync(card => card.Id == request.SupplierId && card.CompanyId == companyId, cancellationToken);
        if (supplier is null)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.SupplierId), "Tedarikçi bulunamadı.")]);
        }

        var balance = await SupplierBalances.OfAsync(_context, companyId, supplier.Id, cancellationToken);
        if (balance <= 0)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Amount), "Güncel borç yok.")]);
        }

        if (request.Amount > balance)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Amount), "Ödeme güncel borçtan büyük olamaz.")]);
        }

        _context.SupplierLedgerEntries.Add(new SupplierLedgerEntry
        {
            CompanyId = companyId,
            SupplierId = supplier.Id,
            EntryType = SupplierLedgerEntryType.Payment,
            TransactionDate = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime),
            Amount = -request.Amount,
            PaymentMethod = request.PaymentMethod,
            DocumentNo = await NumberSeriesBook.NextAsync(_context, companyId, "SupplierPayment", cancellationToken),
            Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim()
        });

        await _context.SaveChangesAsync(cancellationToken);
        return new SupplierBalanceDto { Balance = balance - request.Amount };
    }
}
