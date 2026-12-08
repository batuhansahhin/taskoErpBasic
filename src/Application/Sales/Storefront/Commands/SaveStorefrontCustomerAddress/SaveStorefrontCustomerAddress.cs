using Tasko.Application.Common.Security;
using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Entities;

namespace Tasko.Application.Sales.Storefront.Commands.SaveStorefrontCustomerAddress;

[PortalAuthorize(PortalAudience.StorefrontCustomer)]
public record SaveStorefrontCustomerAddressCommand : IRequest<StorefrontCustomerAddressDto>
{
    public int? AddressId { get; init; }

    public string Title { get; init; } = string.Empty;

    public string RecipientName { get; init; } = string.Empty;

    public string? Phone { get; init; }

    public string City { get; init; } = string.Empty;

    public string? District { get; init; }

    public string FullAddress { get; init; } = string.Empty;

    public bool IsDefault { get; init; }
}

public class StorefrontCustomerAddressDto
{
    public int Id { get; init; }

    public string Title { get; init; } = string.Empty;

    public string RecipientName { get; init; } = string.Empty;

    public string? Phone { get; init; }

    public string City { get; init; } = string.Empty;

    public string? District { get; init; }

    public string FullAddress { get; init; } = string.Empty;

    public bool IsDefault { get; init; }
}

public class SaveStorefrontCustomerAddressCommandValidator : AbstractValidator<SaveStorefrontCustomerAddressCommand>
{
    public SaveStorefrontCustomerAddressCommandValidator()
    {
        RuleFor(command => command.Title).NotEmpty().MaximumLength(40);
        RuleFor(command => command.RecipientName).NotEmpty().MaximumLength(200);
        RuleFor(command => command.Phone).MaximumLength(32);
        RuleFor(command => command.City).NotEmpty().MaximumLength(80);
        RuleFor(command => command.District).MaximumLength(80);
        RuleFor(command => command.FullAddress).NotEmpty().MaximumLength(400);
    }
}

public class SaveStorefrontCustomerAddressCommandHandler : IRequestHandler<SaveStorefrontCustomerAddressCommand, StorefrontCustomerAddressDto>
{
    private readonly IPortalUser _portal;
    private readonly IApplicationDbContext _context;

    public SaveStorefrontCustomerAddressCommandHandler(IApplicationDbContext context, IPortalUser portal)
    {
        _portal = portal;
        _context = context;
    }

    public async Task<StorefrontCustomerAddressDto> Handle(SaveStorefrontCustomerAddressCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var customer = await _context.StorefrontCustomers
            .Include(item => item.Addresses)
            .SingleOrDefaultAsync(item => item.Id == _portal.StorefrontCustomerId && item.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(_portal.StorefrontCustomerId, customer);

        StorefrontCustomerAddress address;
        if (request.AddressId is int addressId)
        {
            address = customer.Addresses.SingleOrDefault(item => item.Id == addressId)!;
            Guard.Against.NotFound(addressId, address);
        }
        else
        {
            address = new StorefrontCustomerAddress { CustomerId = customer.Id };
            _context.StorefrontCustomerAddresses.Add(address);
            customer.Addresses.Add(address);
        }

        address.Title = request.Title.Trim();
        address.RecipientName = request.RecipientName.Trim();
        address.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
        address.City = request.City.Trim();
        address.District = string.IsNullOrWhiteSpace(request.District) ? null : request.District.Trim();
        address.FullAddress = request.FullAddress.Trim();

        var makeDefault = request.IsDefault || customer.Addresses.Count == 0 || !customer.Addresses.Any(item => item.IsDefault && item.Id != address.Id);
        if (makeDefault)
        {
            foreach (var row in customer.Addresses)
            {
                row.IsDefault = false;
            }

            address.IsDefault = true;
        }
        else
        {
            address.IsDefault = false;
        }

        await _context.SaveChangesAsync(cancellationToken);

        return Map(address);
    }

    internal static StorefrontCustomerAddressDto Map(StorefrontCustomerAddress address) => new()
    {
        Id = address.Id,
        Title = address.Title,
        RecipientName = address.RecipientName,
        Phone = address.Phone,
        City = address.City,
        District = address.District,
        FullAddress = address.FullAddress,
        IsDefault = address.IsDefault
    };
}
