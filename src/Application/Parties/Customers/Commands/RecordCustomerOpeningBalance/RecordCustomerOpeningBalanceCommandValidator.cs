namespace Tasko.Application.Parties.Customers.Commands.RecordCustomerOpeningBalance;

public class RecordCustomerOpeningBalanceCommandValidator : AbstractValidator<RecordCustomerOpeningBalanceCommand>
{
    public RecordCustomerOpeningBalanceCommandValidator()
    {
        RuleFor(v => v.CustomerId)
            .GreaterThan(0)
            .WithMessage("Müşteri seçin.");

        RuleFor(v => v.Amount)
            .GreaterThan(0)
            .WithMessage("Devir borç sıfırdan büyük olmalı.");

        RuleFor(v => v.Note)
            .MaximumLength(500);
    }
}
