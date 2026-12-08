namespace Tasko.Application.Parties.Suppliers.Commands.CreateSupplier;

public class CreateSupplierCommandValidator : AbstractValidator<CreateSupplierCommand>
{
    public CreateSupplierCommandValidator()
    {
        RuleFor(v => v.Name)
            .NotEmpty()
            .WithMessage("Tedarikçi adı zorunludur.")
            .MaximumLength(200);
    }
}
