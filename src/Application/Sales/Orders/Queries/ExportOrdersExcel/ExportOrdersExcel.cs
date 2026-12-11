using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Logging;
using Tasko.Application.Common.Security;
using Tasko.Application.Sales.Orders.Queries.GetOrderExcelTemplate;
using Tasko.Application.SystemLogs;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.Orders.Queries.ExportOrdersExcel;

[Authorize(Roles = RoleSets.OrdersRead)]
public record ExportOrdersExcelQuery(MarketplaceOrderStatus? Status) : IRequest<OrderExcelFileDto>;

public class ExportOrdersExcelQueryHandler : IRequestHandler<ExportOrdersExcelQuery, OrderExcelFileDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IOrderExcelWorkbook _workbook;
    private readonly IAuditTrail _audit;

    public ExportOrdersExcelQueryHandler(IApplicationDbContext context, IOrderExcelWorkbook workbook, IAuditTrail audit)
    {
        _context = context;
        _workbook = workbook;
        _audit = audit;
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
        var file = new OrderExcelFileDto
        {
            FileName = "siparisler.xlsx",
            Content = _workbook.Export(rows)
        };
        await _audit.RecordExportAsync("orders", file.FileName, rows.Count, "Excel", request.Status is { } filter ? $"Durum: {filter}" : null);
        return file;
    }
}
