using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.Storefront.Queries.GetB2COrders;

[Authorize(Roles = RoleSets.Channels)]
public record GetB2COrdersQuery : IRequest<IReadOnlyList<B2COrderDto>>;

public class B2COrderDto
{
    public int Id { get; init; }

    public string OrderNumber { get; init; } = string.Empty;

    public string DocumentNo { get; init; } = string.Empty;

    public DateOnly OrderDate { get; init; }

    public string CustomerName { get; init; } = string.Empty;

    public string? Phone { get; init; }

    public string? PaymentMethod { get; init; }

    public PaymentStatus PaymentStatus { get; init; }

    public bool TransferReceived { get; init; }

    public MarketplaceOrderStatus Status { get; init; }

    public string? CargoTrackingCode { get; init; }

    public DeliveryMethod DeliveryMethod { get; init; }

    public int? CarrierId { get; init; }

    public string? CarrierName { get; init; }

    public string? TrackingUrl { get; init; }

    public bool WantGiftPackage { get; init; }

    public string? GiftNote { get; init; }

    public string? InvoiceType { get; init; }

    public string? TaxId { get; init; }

    public string? CompanyTitle { get; init; }

    public bool ReturnRequested { get; init; }

    public string? ReturnRequestNote { get; init; }

    public DateTimeOffset? ReturnRequestedAt { get; init; }

    public decimal ShippingFee { get; init; }

    public decimal Total { get; init; }
}

public class GetB2COrdersQueryHandler : IRequestHandler<GetB2COrdersQuery, IReadOnlyList<B2COrderDto>>
{
    private readonly IApplicationDbContext _context;

    public GetB2COrdersQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<B2COrderDto>> Handle(GetB2COrdersQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var rows = await _context.MarketplaceOrders.AsNoTracking()
            .Include(order => order.StockDocument)
            .Include(order => order.Lines)
            .Include(order => order.Carrier)
            .Where(order => order.CompanyId == companyId && order.Channel == SalesChannel.B2C)
            .ToListAsync(cancellationToken);

        return rows
            .OrderByDescending(order => order.OrderDate)
            .ThenByDescending(order => order.Id)
            .Select(B2COrderMap.From)
            .ToList();
    }
}

internal static class B2COrderMap
{
    public static B2COrderDto From(Domain.Entities.MarketplaceOrder order)
    {
        var goods = order.Lines.Sum(line => line.Quantity * line.UnitPrice);
        return new B2COrderDto
        {
            Id = order.Id,
            OrderNumber = order.OrderNumber,
            DocumentNo = order.StockDocument?.DocumentNo ?? string.Empty,
            OrderDate = order.OrderDate,
            CustomerName = order.CustomerName,
            Phone = order.Phone,
            PaymentMethod = order.PaymentMethod,
            PaymentStatus = order.PaymentStatus,
            TransferReceived = order.TransferReceived,
            Status = order.Status,
            CargoTrackingCode = order.CargoTrackingCode,
            DeliveryMethod = order.DeliveryMethod,
            CarrierId = order.CarrierId,
            CarrierName = order.Carrier?.Name,
            TrackingUrl = order.Carrier?.TrackingUrl(order.CargoTrackingCode),
            WantGiftPackage = order.WantGiftPackage,
            GiftNote = order.GiftNote,
            InvoiceType = order.InvoiceType,
            TaxId = order.TaxId,
            CompanyTitle = order.CompanyTitle,
            ReturnRequested = order.ReturnRequested,
            ReturnRequestNote = order.ReturnRequestNote,
            ReturnRequestedAt = order.ReturnRequestedAt,
            ShippingFee = order.ShippingFee,
            Total = goods - order.DiscountAmount + order.ShippingFee
        };
    }
}
