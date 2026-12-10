using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;

namespace Tasko.Application.Reports.Queries.GetSalesProfit;

[Authorize(Roles = RoleSets.Finance)]
public record GetSalesProfitQuery : IRequest<SalesProfitDto>
{
    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    public SalesChannelGroup Channel { get; init; } = SalesChannelGroup.All;
}

public class GetSalesProfitQueryValidator : AbstractValidator<GetSalesProfitQuery>
{
    public GetSalesProfitQueryValidator()
    {
        RuleFor(query => query).Must(query => query.From is null || query.To is null || query.From <= query.To)
            .WithMessage("Başlangıç tarihi bitişten sonra olamaz.");
    }
}

public class SalesProfitDto
{
    public IReadOnlyList<SalesProfitRowDto> Items { get; init; } = [];

    public decimal QuantitySold { get; init; }

    public decimal NetSales { get; init; }

    public decimal CostOfGoods { get; init; }

    public decimal MarketplaceDeduction { get; init; }

    public decimal NetProfit { get; init; }
}

public class SalesProfitRowDto
{
    public int StockCardId { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public decimal QuantitySold { get; init; }

    public decimal NetSales { get; init; }

    public decimal CostOfGoods { get; init; }

    public decimal MarketplaceDeduction { get; init; }

    public decimal NetProfit { get; init; }
}

public class GetSalesProfitQueryHandler : IRequestHandler<GetSalesProfitQuery, SalesProfitDto>
{
    private static readonly StockDocumentType[] SaleTypes =
    [
        StockDocumentType.MarketplaceSale,
        StockDocumentType.B2BSale,
        StockDocumentType.StoreSale
    ];

    private readonly IApplicationDbContext _context;

    public GetSalesProfitQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<SalesProfitDto> Handle(GetSalesProfitQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var query = _context.StockDocumentLines.AsNoTracking()
            .Where(line => line.StockDocument.CompanyId == companyId
                && line.StockDocument.Status == DocumentStatus.Posted
                && SaleTypes.Contains(line.StockDocument.DocumentType));

        query = request.Channel switch
        {
            SalesChannelGroup.B2C => query.Where(line =>
                line.StockDocument.DocumentType == StockDocumentType.MarketplaceSale
                && _context.MarketplaceOrders.Any(order =>
                    order.StockDocumentId == line.StockDocumentId && order.Channel == SalesChannel.B2C)),
            SalesChannelGroup.Marketplace => query.Where(line =>
                line.StockDocument.DocumentType == StockDocumentType.MarketplaceSale
                && _context.MarketplaceOrders.Any(order =>
                    order.StockDocumentId == line.StockDocumentId
                    && order.Channel != SalesChannel.B2C
                    && order.Channel != SalesChannel.B2B)),
            SalesChannelGroup.Store => query.Where(line => line.StockDocument.DocumentType == StockDocumentType.StoreSale),
            _ => query
        };

        if (request.From is DateOnly from)
        {
            query = query.Where(line => line.StockDocument.DocumentDate >= from);
        }

        if (request.To is DateOnly to)
        {
            query = query.Where(line => line.StockDocument.DocumentDate <= to);
        }

        var lines = await query
            .Select(line => new
            {
                line.StockCardId,
                line.StockCard.Code,
                line.StockCard.Name,
                line.Quantity,
                line.UnitCost,
                line.UnitPrice,
                line.ChannelDeductionSnapshot,
                line.NetProfitSnapshot
            })
            .ToListAsync(cancellationToken);

        var items = lines
            .GroupBy(line => new { line.StockCardId, line.Code, line.Name })
            .Select(group => new SalesProfitRowDto
            {
                StockCardId = group.Key.StockCardId,
                Code = group.Key.Code,
                Name = group.Key.Name,
                QuantitySold = group.Sum(line => line.Quantity),
                NetSales = group.Sum(line => line.Quantity * line.UnitPrice),
                CostOfGoods = group.Sum(line => line.Quantity * line.UnitCost),
                MarketplaceDeduction = group.Sum(line => line.ChannelDeductionSnapshot),
                NetProfit = group.Sum(line => line.NetProfitSnapshot)
            })
            .OrderBy(row => row.Code)
            .ToList();

        return new SalesProfitDto
        {
            Items = items,
            QuantitySold = items.Sum(item => item.QuantitySold),
            NetSales = items.Sum(item => item.NetSales),
            CostOfGoods = items.Sum(item => item.CostOfGoods),
            MarketplaceDeduction = items.Sum(item => item.MarketplaceDeduction),
            NetProfit = items.Sum(item => item.NetProfit)
        };
    }
}
