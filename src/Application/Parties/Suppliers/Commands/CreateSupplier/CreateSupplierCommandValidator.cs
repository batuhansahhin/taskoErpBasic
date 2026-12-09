namespace Tasko.Application.Parties.Suppliers.Commands.CreateSupplier;

public class CreateSupplierCommandValidator : AbstractValidator<CreateSupplierCommand>
{
    public CreateSupplierCommandValidator()
    {
        Include(new PartyCardInputValidator());
    }
}
