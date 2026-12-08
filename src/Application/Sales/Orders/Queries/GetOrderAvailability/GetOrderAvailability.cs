using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Sales.Orders.Queries.GetOrderAvailability;

[Authorize(Roles = RoleSets.OrdersRead)]
public record GetOrderAvailabilityQuery(string? Search) : IRequest<IReadOnlyList<OrderAvailabilityDto>>;

public class OrderAvailabilityDto
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string? Barcode { get; init; }

    public decimal NetQuantity { get; init; }
}

public class GetOrderAvailabilityQueryHandler : IRequestHandler<GetOrderAvailabilityQuery, IReadOnlyList<OrderAvailabilityDto>>
{
    private readonly IApplicationDbContext _context;

    public GetOrderAvailabilityQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<OrderAvailabilityDto>> Handle(GetOrderAvailabilityQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var rows = await OrderAvailability.ListAsync(_context, companyId, cancellationToken);
        var term = request.Search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            rows = rows.Where(row =>
                row.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || row.Code.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (row.Barcode != null && row.Barcode.Contains(term, StringComparison.OrdinalIgnoreCase))).ToList();
        }

        return rows.Select(row => new OrderAvailabilityDto
        {
            Id = row.StockCardId,
            Code = row.Code,
            Name = row.Name,
            Barcode = row.Barcode,
            NetQuantity = row.NetQuantity
        }).ToList();
    }
}
