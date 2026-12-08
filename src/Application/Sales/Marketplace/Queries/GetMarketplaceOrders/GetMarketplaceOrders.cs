using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.Marketplace.Queries.GetMarketplaceOrders;

[Authorize(Roles = RoleSets.OrdersRead)]
public record GetMarketplaceOrdersQuery(MarketplaceOrderStatus? Status) : IRequest<IReadOnlyList<MarketplaceOrderListItemDto>>;

public class MarketplaceOrderListItemDto
{
    public int Id { get; init; }

    public string OrderNumber { get; init; } = string.Empty;

    public SalesChannel Channel { get; init; }

    public DateOnly OrderDate { get; init; }

    public string CustomerName { get; init; } = string.Empty;

    public string? City { get; init; }

    public string? District { get; init; }

    public string? CargoTrackingCode { get; init; }

    public MarketplaceOrderStatus Status { get; init; }

    public string DocumentNo { get; init; } = string.Empty;

    public decimal Total { get; init; }
}

public class GetMarketplaceOrdersQueryHandler : IRequestHandler<GetMarketplaceOrdersQuery, IReadOnlyList<MarketplaceOrderListItemDto>>
{
    private readonly IApplicationDbContext _context;

    public GetMarketplaceOrdersQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<MarketplaceOrderListItemDto>> Handle(GetMarketplaceOrdersQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var query = _context.MarketplaceOrders
            .AsNoTracking()
            .Where(order => order.CompanyId == companyId);
        if (request.Status is MarketplaceOrderStatus status)
        {
            query = query.Where(order => order.Status == status);
        }

        var rows = await query
            .OrderByDescending(order => order.OrderDate)
            .ThenByDescending(order => order.Id)
            .Select(order => new
            {
                order.Id,
                order.OrderNumber,
                order.Channel,
                order.OrderDate,
                order.CustomerName,
                order.City,
                order.District,
                order.CargoTrackingCode,
                order.Status,
                DocumentNo = order.StockDocument != null ? order.StockDocument.DocumentNo : string.Empty,
                Total = order.Lines.Sum(line => line.Quantity * line.UnitPrice)
            })
            .ToListAsync(cancellationToken);

        return rows.Select(item => new MarketplaceOrderListItemDto
        {
            Id = item.Id,
            OrderNumber = item.OrderNumber,
            Channel = item.Channel,
            OrderDate = item.OrderDate,
            CustomerName = item.CustomerName,
            City = item.City,
            District = item.District,
            CargoTrackingCode = item.CargoTrackingCode,
            Status = item.Status,
            DocumentNo = item.DocumentNo,
            Total = item.Total
        }).ToList();
    }
}
