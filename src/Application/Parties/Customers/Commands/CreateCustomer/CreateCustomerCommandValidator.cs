namespace Tasko.Application.Parties.Customers.Commands.CreateCustomer;

public class CreateCustomerCommandValidator : AbstractValidator<CreateCustomerCommand>
{
    public CreateCustomerCommandValidator()
    {
        Include(new PartyCardInputValidator());

        RuleFor(v => v.CreditLimit)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Kredi limiti negatif olamaz.");
        RuleFor(v => v.RiskLimitAction).IsInEnum();
    }
}
