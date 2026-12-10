using Tasko.Domain.Enums;
using Tasko.Domain.Finance;

namespace Tasko.Application.Finance.FinanceDocuments;

/// <summary>Finans fişi satırı girişi: kart türü + kart, taraf (borç/alacak), tutar.</summary>
public record FinanceDocumentLineInput
{
    public FinanceAccountKind AccountKind { get; init; }

    public int AccountId { get; init; }

    public FinanceSide Side { get; init; }

    public decimal Amount { get; init; }

    /// <summary>Tahsilat/tediye kasası veya havale bankası.</summary>
    public bool IsHeader { get; init; }

    public string? Note { get; init; }

    /// <summary>Yalnız masraf satırında; boşsa masraf kartının alış KDV oranı gelir.</summary>
    public decimal? VatRate { get; init; }
}

public class FinanceDocumentLineInputValidator : AbstractValidator<FinanceDocumentLineInput>
{
    public FinanceDocumentLineInputValidator()
    {
        RuleFor(v => v.AccountKind).IsInEnum().WithMessage("Kart türü geçersiz.");
        RuleFor(v => v.AccountId).GreaterThan(0).WithMessage("Satırda kart seçilmeli.");
        RuleFor(v => v.Side).IsInEnum().WithMessage("Borç/alacak tarafı geçersiz.");
        RuleFor(v => v.Amount).GreaterThan(0).WithMessage("Tutar sıfırdan büyük olmalı.")
            .PrecisionScale(18, 2, ignoreTrailingZeros: true).WithMessage("Tutar en fazla 2 ondalık olmalı.");
        RuleFor(v => v.Note).MaximumLength(250);
        RuleFor(v => v.VatRate).InclusiveBetween(0, 100).When(v => v.VatRate is not null).WithMessage("KDV oranı 0 ile 100 arasında olmalı.");
    }
}
