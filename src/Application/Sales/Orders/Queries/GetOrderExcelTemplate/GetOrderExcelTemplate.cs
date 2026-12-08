using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;

namespace Tasko.Application.Sales.Orders.Queries.GetOrderExcelTemplate;

[Authorize(Roles = RoleSets.OrdersRead)]
public record GetOrderExcelTemplateQuery : IRequest<OrderExcelFileDto>;

public class OrderExcelFileDto
{
    public string FileName { get; init; } = string.Empty;

    public byte[] Content { get; init; } = [];
}

public class GetOrderExcelTemplateQueryHandler : IRequestHandler<GetOrderExcelTemplateQuery, OrderExcelFileDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IOrderExcelWorkbook _workbook;

    public GetOrderExcelTemplateQueryHandler(IApplicationDbContext context, IOrderExcelWorkbook workbook)
    {
        _context = context;
        _workbook = workbook;
    }

    public async Task<OrderExcelFileDto> Handle(GetOrderExcelTemplateQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var stock = await OrderAvailability.ListAsync(_context, companyId, cancellationToken);
        var content = _workbook.CreateTemplate(stock
            .Where(row => !string.IsNullOrWhiteSpace(row.Barcode))
            .Select(row => new OrderTemplateStockRow(row.Barcode, $"{row.Code} {row.Name}", row.NetQuantity))
            .ToList());
        return new OrderExcelFileDto { FileName = "siparis-sablonu.xlsx", Content = content };
    }
}
