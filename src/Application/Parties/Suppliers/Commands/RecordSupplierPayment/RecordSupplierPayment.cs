using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Finance.FinanceDocuments;
using Tasko.Domain.Enums;
using Tasko.Domain.Finance;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Parties.Suppliers.Commands.RecordSupplierPayment;

/// <summary>
/// Tedarikçi ödemesi. Kasa (nakit veya şirket kredi kartı kasası) seçilirse tediye makbuzu, banka seçilirse gönderilen havale fişi
/// oluşur ve işlenir: kasa/banka alacak, tedarikçi borç.
/// </summary>
[Authorize(Roles = RoleSets.PartiesWrite)]
public record RecordSupplierPaymentCommand : IRequest<SupplierBalanceDto>
{
    public int SupplierId { get; init; }

    public decimal Amount { get; init; }

    public PaymentMethod PaymentMethod { get; init; }

    /// <summary>Paranın çıktığı kasa; banka hesabıyla birlikte verilmez.</summary>
    public int? CashAccountId { get; init; }

    /// <summary>Paranın çıktığı banka hesabı; kasayla birlikte verilmez.</summary>
    public int? BankAccountId { get; init; }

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
        RuleFor(v => v)
            .Must(v => (v.CashAccountId is not null) ^ (v.BankAccountId is not null))
            .WithName("CashAccountId")
            .WithMessage("Ödemenin çıkacağı kasa veya banka hesabını seçin (yalnız biri).");
        RuleFor(v => v.Note).MaximumLength(500);
    }
}

public class RecordSupplierPaymentCommandHandler : IRequestHandler<RecordSupplierPaymentCommand, SupplierBalanceDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IFinancePostingService _posting;
    private readonly TimeProvider _timeProvider;

    public RecordSupplierPaymentCommandHandler(IApplicationDbContext context, TimeProvider timeProvider, IFinancePostingService posting)
    {
        _context = context;
        _posting = posting;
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

        var type = request.CashAccountId is not null ? FinanceDocumentType.Payment : FinanceDocumentType.OutgoingTransfer;
        await QuickFinanceDocument.CreateAndPostAsync(
            _context, _posting, companyId, type,
            DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime), request.Note,
            [
                QuickFinanceDocument.Header(request.CashAccountId, request.BankAccountId, FinanceSide.Credit, request.Amount),
                new FinanceDocumentLineInput
                {
                    AccountKind = FinanceAccountKind.Supplier, AccountId = supplier.Id, Side = FinanceSide.Debit, Amount = request.Amount, Note = request.Note
                }
            ],
            request.PaymentMethod, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        return new SupplierBalanceDto { Balance = balance - request.Amount };
    }
}
