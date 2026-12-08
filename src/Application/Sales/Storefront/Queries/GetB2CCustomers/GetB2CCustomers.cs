using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.Storefront.Queries.GetB2CCustomers;

[Authorize(Roles = RoleSets.Channels)]
public record GetB2CCustomersQuery : IRequest<B2CCustomersSummaryDto>;

public class B2CCustomersSummaryDto
{
    public int CustomerCount { get; init; }

    public int OrderCount { get; init; }

    public decimal OrderTotal { get; init; }

    public IReadOnlyList<B2CCustomerRowDto> Customers { get; init; } = [];
}

public class B2CCustomerRowDto
{
    public int Id { get; init; }

    public string FullName { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public string? Phone { get; init; }

    public bool IsCorporate { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    public int OrderCount { get; init; }

    public decimal OrderTotal { get; init; }
}

public class GetB2CCustomersQueryHandler : IRequestHandler<GetB2CCustomersQuery, B2CCustomersSummaryDto>
{
    private readonly IApplicationDbContext _context;

    public GetB2CCustomersQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<B2CCustomersSummaryDto> Handle(GetB2CCustomersQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var customers = await _context.StorefrontCustomers.AsNoTracking()
            .Where(customer => customer.CompanyId == companyId)
            .OrderByDescending(customer => customer.CreatedAt)
            .ToListAsync(cancellationToken);

        var orders = await _context.MarketplaceOrders.AsNoTracking()
            .Include(order => order.Lines)
            .Where(order => order.CompanyId == companyId
                && order.Channel == SalesChannel.B2C
                && order.StorefrontCustomerId != null)
            .ToListAsync(cancellationToken);

        var byCustomer = orders
            .GroupBy(order => order.StorefrontCustomerId!.Value)
            .ToDictionary(
                group => group.Key,
                group => (
                    Count: group.Count(),
                    Total: group.Sum(order => order.Lines.Sum(line => line.Quantity * line.UnitPrice) - order.DiscountAmount + order.ShippingFee)));

        var rows = customers.Select(customer =>
        {
            byCustomer.TryGetValue(customer.Id, out var stats);
            return new B2CCustomerRowDto
            {
                Id = customer.Id,
                FullName = customer.FullName,
                Email = customer.Email,
                Phone = customer.Phone,
                IsCorporate = !string.IsNullOrWhiteSpace(customer.TaxId) || !string.IsNullOrWhiteSpace(customer.CompanyTitle),
                CreatedAt = customer.CreatedAt,
                OrderCount = stats.Count,
                OrderTotal = stats.Total
            };
        }).ToList();

        return new B2CCustomersSummaryDto
        {
            CustomerCount = rows.Count,
            OrderCount = rows.Sum(row => row.OrderCount),
            OrderTotal = rows.Sum(row => row.OrderTotal),
            Customers = rows
        };
    }
}
