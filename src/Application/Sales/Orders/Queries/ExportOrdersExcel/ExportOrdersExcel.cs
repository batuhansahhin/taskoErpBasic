using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Sales.Orders.Queries.GetOrderExcelTemplate;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.Orders.Queries.ExportOrdersExcel;

[Authorize(Roles = RoleSets.OrdersRead)]
public record ExportOrdersExcelQuery(MarketplaceOrderStatus? Status) : IRequest<OrderExcelFileDto>;

public class ExportOrdersExcelQueryHandler : IRequestHandler<ExportOrdersExcelQuery, OrderExcelFileDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IOrderExcelWorkbook _workbook;

    public ExportOrdersExcelQueryHandler(IApplicationDbContext context, IOrderExcelWorkbook workbook)
    {
        _context = context;
        _workbook = workbook;
    }

    public async Task<OrderExcelFileDto> Handle(ExportOrdersExcelQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var orders = _context.MarketplaceOrders.AsNoTracking().Where(order => order.CompanyId == companyId);
        if (request.Status is MarketplaceOrderStatus status)
        {
            orders = orders.Where(order => order.Status == status);
        }

        var rows = await orders
            .OrderByDescending(order => order.OrderDate)
            .ThenByDescending(order => order.Id)
            .SelectMany(order => order.Lines.Select(line => new OrderExportLine(
                order.OrderNumber,
                order.Channel.ToString(),
                order.OrderDate,
                order.CustomerName,
                order.City,
                order.District,
                order.CargoTrackingCode,
                line.ExternalBarcode,
                line.Quantity,
                line.UnitPrice,
                order.StockDocument != null ? order.StockDocument.DocumentNo : string.Empty,
                order.Status.ToString())))
            .ToListAsync(cancellationToken);
        return new OrderExcelFileDto
        {
            FileName = "siparisler.xlsx",
            Content = _workbook.Export(rows)
        };
    }
}
