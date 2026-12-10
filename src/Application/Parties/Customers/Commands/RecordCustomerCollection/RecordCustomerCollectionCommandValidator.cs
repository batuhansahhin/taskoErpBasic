using Tasko.Domain.Enums;

namespace Tasko.Application.Parties.Customers.Commands.RecordCustomerCollection;

public class RecordCustomerCollectionCommandValidator : AbstractValidator<RecordCustomerCollectionCommand>
{
    public RecordCustomerCollectionCommandValidator()
    {
        RuleFor(v => v.CustomerId)
            .GreaterThan(0)
            .WithMessage("Müşteri seçin.");

        RuleFor(v => v.Amount)
            .GreaterThan(0)
            .WithMessage("Tahsilat tutarı sıfırdan büyük olmalı.");

        RuleFor(v => v.PaymentMethod)
            .Must(method => method is PaymentMethod.Cash or PaymentMethod.Card)
            .WithMessage("Tahsilat nakit veya kart olmalı.");

        RuleFor(v => v)
            .Must(v => (v.CashAccountId is not null) ^ (v.BankAccountId is not null))
            .WithName("CashAccountId")
            .WithMessage("Tahsilatın gireceği kasa veya banka hesabını seçin (yalnız biri).");

        RuleFor(v => v.Note)
            .MaximumLength(500);
    }
}
