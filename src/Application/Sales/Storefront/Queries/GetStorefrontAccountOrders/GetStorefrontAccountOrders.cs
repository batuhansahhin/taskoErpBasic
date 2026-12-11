using Tasko.Application.Common.Security;
using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Sales.Storefront.Queries.TrackStorefrontOrder;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.Storefront.Queries.GetStorefrontAccountOrders;

[PortalAuthorize(PortalAudience.StorefrontCustomer)]
public record GetStorefrontAccountOrdersQuery : IRequest<IReadOnlyList<StorefrontAccountOrderDto>>;

public class StorefrontAccountOrderLineDto
{
    public string Name { get; init; } = string.Empty;

    public string Slug { get; init; } = string.Empty;

    public decimal Quantity { get; init; }

    public decimal UnitPrice { get; init; }
}

public class StorefrontAccountOrderDto
{
    public int Id { get; init; }

    public string OrderNumber { get; init; } = string.Empty;

    public string DocumentNo { get; init; } = string.Empty;

    public DateOnly OrderDate { get; init; }

    public string Status { get; init; } = string.Empty;

    public string StatusKey { get; init; } = string.Empty;

    public string? CargoTrackingCode { get; init; }

    public bool WantGiftPackage { get; init; }

    public string? GiftNote { get; init; }

    public string? InvoiceType { get; init; }

    public string? TaxId { get; init; }

    public string? CompanyTitle { get; init; }

    public bool ReturnRequested { get; init; }

    public string? ReturnRequestNote { get; init; }

    public bool CanRequestReturn { get; init; }

    public decimal ShippingFee { get; init; }

    public decimal DiscountAmount { get; init; }

    public decimal Total { get; init; }

    public bool CanCancel { get; init; }

    /// <summary>Siparişin e-arşiv faturası kesilmişse numarası ve anahtarlı PDF linki.</summary>
    public string? InvoiceNo { get; init; }

    public string? InvoicePdfUrl { get; init; }

    public IReadOnlyList<StorefrontOrderStageDto> Stages { get; init; } = [];

    public IReadOnlyList<StorefrontAccountOrderLineDto> Lines { get; init; } = [];
}

public class GetStorefrontAccountOrdersQueryHandler : IRequestHandler<GetStorefrontAccountOrdersQuery, IReadOnlyList<StorefrontAccountOrderDto>>
{
    private readonly IPortalUser _portal;
    private readonly IApplicationDbContext _context;

    public GetStorefrontAccountOrdersQueryHandler(IApplicationDbContext context, IPortalUser portal)
    {
        _portal = portal;
        _context = context;
    }

    public async Task<IReadOnlyList<StorefrontAccountOrderDto>> Handle(GetStorefrontAccountOrdersQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var rows = await _context.MarketplaceOrders.AsNoTracking()
            .Include(order => order.StockDocument)
            .Include(order => order.Lines)
            .ThenInclude(line => line.StockCard)
            .Where(order => order.CompanyId == companyId
                && order.Channel == SalesChannel.B2C
                && order.StorefrontCustomerId == _portal.StorefrontCustomerId)
            .ToListAsync(cancellationToken);

        return rows
            .OrderByDescending(order => order.OrderDate)
            .ThenByDescending(order => order.Id)
            .Select(StorefrontAccountOrders.Map)
            .ToList();
    }
}

internal static class StorefrontAccountOrders
{
    public static StorefrontAccountOrderDto Map(Domain.Entities.MarketplaceOrder order)
    {
        var goods = order.Lines.Sum(line => line.Quantity * line.UnitPrice);
        return new StorefrontAccountOrderDto
        {
            Id = order.Id,
            OrderNumber = order.OrderNumber,
            DocumentNo = order.StockDocument?.DocumentNo ?? string.Empty,
            OrderDate = order.OrderDate,
            Status = StorefrontOrders.Label(order.Status),
            StatusKey = order.Status.ToString(),
            CargoTrackingCode = order.CargoTrackingCode,
            WantGiftPackage = order.WantGiftPackage,
            GiftNote = order.GiftNote,
            InvoiceType = order.InvoiceType,
            TaxId = order.TaxId,
            CompanyTitle = order.CompanyTitle,
            ReturnRequested = order.ReturnRequested,
            ReturnRequestNote = order.ReturnRequestNote,
            CanRequestReturn = !order.ReturnRequested
                && order.Status is MarketplaceOrderStatus.Packed or MarketplaceOrderStatus.Shipped,
            ShippingFee = order.ShippingFee,
            DiscountAmount = order.DiscountAmount,
            Total = goods - order.DiscountAmount + order.ShippingFee,
            CanCancel = order.Status == MarketplaceOrderStatus.New,
            InvoiceNo = StorefrontOrders.InvoiceNo(order),
            InvoicePdfUrl = StorefrontOrders.InvoicePdfUrl(order),
            Stages = StorefrontOrders.Stages(order.Status),
            Lines = order.Lines.Select(line => new StorefrontAccountOrderLineDto
            {
                Name = line.StockCard?.Name ?? line.ExternalBarcode,
                Slug = line.StockCard?.Slug ?? string.Empty,
                Quantity = line.Quantity,
                UnitPrice = line.UnitPrice
            }).ToList()
        };
    }
}
