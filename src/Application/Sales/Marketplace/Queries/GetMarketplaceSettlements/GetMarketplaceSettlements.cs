using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Parties.Customers;
using Tasko.Application.Sales.ChannelSales;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.Marketplace.Queries.GetMarketplaceSettlements;

/// <summary>
/// Sprint 8.3: kargolanıp cariye yazılmış pazaryeri siparişlerinin satış, kesinti ve hakediş tutarları; üstte her
/// pazaryerinin açık hakediş bakiyesi (pazaryeri carisinin bakiyesi). Hakediş tahsilatı Finans Fişleri'nden girilir.
/// </summary>
[Authorize(Roles = RoleSets.Settlements)]
public record GetMarketplaceSettlementsQuery(SalesChannel? Channel = null) : IRequest<MarketplaceSettlementsDto>;

public class MarketplaceSettlementsDto
{
    public IReadOnlyList<MarketplaceSettlementBalanceDto> Balances { get; init; } = [];

    public IReadOnlyList<MarketplaceSettlementRowDto> Orders { get; init; } = [];
}

public class MarketplaceSettlementBalanceDto
{
    public SalesChannel Channel { get; init; }

    public string Name { get; init; } = string.Empty;

    public string CustomerCode { get; init; } = string.Empty;

    public int? CustomerId { get; init; }

    /// <summary>Pazaryerinden beklenen, henüz tahsil edilmemiş hakediş (cari bakiyesi).</summary>
    public decimal OpenBalance { get; init; }
}

public class MarketplaceSettlementRowDto
{
    public int Id { get; init; }

    public SalesChannel Channel { get; init; }

    public string OrderNumber { get; init; } = string.Empty;

    public DateOnly OrderDate { get; init; }

    public string DocumentNo { get; init; } = string.Empty;

    public MarketplaceOrderStatus Status { get; init; }

    public decimal SaleTotal { get; init; }

    public decimal Deduction { get; init; }

    public decimal Settlement { get; init; }
}

public class GetMarketplaceSettlementsQueryHandler : IRequestHandler<GetMarketplaceSettlementsQuery, MarketplaceSettlementsDto>
{
    private static readonly SalesChannel[] Marketplaces = [SalesChannel.Trendyol, SalesChannel.Hepsiburada, SalesChannel.Ciceksepeti];

    private readonly IApplicationDbContext _context;

    public GetMarketplaceSettlementsQueryHandler(IApplicationDbContext context) => _context = context;

    public async Task<MarketplaceSettlementsDto> Handle(GetMarketplaceSettlementsQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var channels = request.Channel is SalesChannel channel && Marketplaces.Contains(channel) ? [channel] : Marketplaces;

        var codes = channels.ToDictionary(MarketplaceCustomer.CodeFor);
        var codeList = codes.Keys.ToList();
        var customers = await _context.Customers.AsNoTracking()
            .Where(customer => customer.CompanyId == companyId && codeList.Contains(customer.Code))
            .Select(customer => new { customer.Id, customer.Code })
            .ToListAsync(cancellationToken);
        var customerIds = customers.Select(customer => customer.Id).ToList();
        var balances = (await _context.CustomerLedgerEntries.AsNoTracking()
                .Where(entry => entry.CompanyId == companyId && customerIds.Contains(entry.CustomerId))
                .Select(entry => new { entry.CustomerId, entry.Amount })
                .ToListAsync(cancellationToken))
            .GroupBy(entry => entry.CustomerId)
            .ToDictionary(group => group.Key, group => group.Sum(entry => entry.Amount));

        var orders = await _context.MarketplaceOrders.AsNoTracking()
            .Include(order => order.Lines)
            .Include(order => order.StockDocument)
            .Where(order => order.CompanyId == companyId && channels.Contains(order.Channel) && order.SaleRecordedAt != null)
            .OrderByDescending(order => order.OrderDate)
            .ThenByDescending(order => order.Id)
            .ToListAsync(cancellationToken);

        return new MarketplaceSettlementsDto
        {
            Balances = channels.Select(item =>
            {
                var code = MarketplaceCustomer.CodeFor(item);
                var customer = customers.SingleOrDefault(card => card.Code == code);
                return new MarketplaceSettlementBalanceDto
                {
                    Channel = item,
                    Name = MarketplaceCustomer.NameFor(item),
                    CustomerCode = code,
                    CustomerId = customer?.Id,
                    OpenBalance = customer is null ? 0m : decimal.Round(balances.GetValueOrDefault(customer.Id), 2, MidpointRounding.AwayFromZero)
                };
            }).ToList(),
            Orders = orders.Select(order =>
            {
                var total = ChannelSalePosting.Total(order);
                var deduction = MarketplaceSettlement.Deduction(order);
                return new MarketplaceSettlementRowDto
                {
                    Id = order.Id,
                    Channel = order.Channel,
                    OrderNumber = order.OrderNumber,
                    OrderDate = order.OrderDate,
                    DocumentNo = order.StockDocument?.DocumentNo ?? string.Empty,
                    Status = order.Status,
                    SaleTotal = total,
                    Deduction = deduction,
                    Settlement = total - deduction
                };
            }).ToList()
        };
    }
}
