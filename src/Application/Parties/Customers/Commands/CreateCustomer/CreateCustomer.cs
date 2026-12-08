using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Parties;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;

namespace Tasko.Application.Parties.Customers.Commands.CreateCustomer;

[Authorize(Roles = RoleSets.PartiesWrite)]
public record CreateCustomerCommand : IRequest<int>
{
    public string Name { get; init; } = string.Empty;

    public string? Phone { get; init; }

    public decimal CreditLimit { get; init; }

    public string? Note { get; init; }

    public PartyKind PartyKind { get; init; } = PartyKind.Company;

    public string? InvoiceCity { get; init; }

    public string? InvoiceDistrict { get; init; }

    public string? InvoiceAddress { get; init; }

    public bool IsB2BDealer { get; init; }

    public string? DealerLoginCode { get; init; }

    public string? DealerPassword { get; init; }
}

public class CreateCustomerCommandHandler : IRequestHandler<CreateCustomerCommand, int>
{
    private readonly IApplicationDbContext _context;
    private readonly IDealerPasswordHasher _passwords;

    public CreateCustomerCommandHandler(IApplicationDbContext context, IDealerPasswordHasher passwords)
    {
        _context = context;
        _passwords = passwords;
    }

    public async Task<int> Handle(CreateCustomerCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var customer = new Customer
        {
            CompanyId = companyId,
            Code = await PartyNumbers.NextAsync(_context, companyId, "Customer", cancellationToken),
            Name = request.Name.Trim(),
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            CreditLimit = request.CreditLimit,
            Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
            PartyKind = request.PartyKind == 0 ? PartyKind.Company : request.PartyKind,
            InvoiceCity = Clean(request.InvoiceCity),
            InvoiceDistrict = Clean(request.InvoiceDistrict),
            InvoiceAddress = Clean(request.InvoiceAddress)
        };
        await DealerCredentials.ApplyAsync(
            _context,
            _passwords,
            customer,
            request.IsB2BDealer,
            request.DealerLoginCode,
            request.DealerPassword,
            cancellationToken);

        _context.Customers.Add(customer);
        await _context.SaveChangesAsync(cancellationToken);
        return customer.Id;
    }

    private static string? Clean(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
