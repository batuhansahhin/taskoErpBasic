namespace Tasko.Application.Parties.Customers.Commands.CreateCustomer;

public class CreateCustomerCommandValidator : AbstractValidator<CreateCustomerCommand>
{
    public CreateCustomerCommandValidator()
    {
        RuleFor(v => v.Name)
            .NotEmpty()
            .WithMessage("Müşteri adı zorunludur.")
            .MaximumLength(200);

        RuleFor(v => v.Phone)
            .MaximumLength(32);

        RuleFor(v => v.CreditLimit)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Kredi limiti negatif olamaz.");

        RuleFor(v => v.Note)
            .MaximumLength(500);
    }
}
