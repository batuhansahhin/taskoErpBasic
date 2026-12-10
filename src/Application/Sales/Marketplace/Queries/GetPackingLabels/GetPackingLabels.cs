using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Sales.ChannelSales;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.Marketplace.Queries.GetPackingLabels;

[Authorize(Roles = RoleSets.OrdersRead)]
public record GetPackingLabelsQuery : IRequest<IReadOnlyList<PackingLabelDto>>;

public class PackingLabelLineDto
{
    public string Name { get; init; } = string.Empty;

    public decimal Quantity { get; init; }
}

public class PackingLabelDto
{
    public int Id { get; init; }

    public string OrderNumber { get; init; } = string.Empty;

    public SalesChannel Channel { get; init; }

    public string CustomerName { get; init; } = string.Empty;

    public string? City { get; init; }

    public string? District { get; init; }

    public string? CargoTrackingCode { get; init; }

    public DeliveryMethod DeliveryMethod { get; init; }

    /// <summary>Vitrin siparişinin taşıyıcısı; pazaryeri siparişinde ve mağazadan teslimde boş.</summary>
    public string? CarrierName { get; init; }

    public bool WantGiftPackage { get; init; }

    public string? GiftNote { get; init; }

    public string? InvoiceType { get; init; }

    public string? TaxId { get; init; }

    public string? CompanyTitle { get; init; }

    public IReadOnlyList<PackingLabelLineDto> Lines { get; init; } = [];
}

public class GetPackingLabelsQueryHandler : IRequestHandler<GetPackingLabelsQuery, IReadOnlyList<PackingLabelDto>>
{
    private readonly IApplicationDbContext _context;

    public GetPackingLabelsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<PackingLabelDto>> Handle(GetPackingLabelsQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var orders = await _context.MarketplaceOrders
            .AsNoTracking()
            .Where(order => order.CompanyId == companyId
                && (order.Status == MarketplaceOrderStatus.New || order.Status == MarketplaceOrderStatus.Packed)
                // Ödemesi alınmamış vitrin siparişi paketlenemez; etikete de gelmez (ChannelSalePosting.IsPaymentCleared).
                && (order.Channel != SalesChannel.B2C
                    || (order.PaymentMethod == ChannelSalePosting.CardPayment
                        ? order.PaymentStatus == PaymentStatus.Paid
                        : order.PaymentMethod != ChannelSalePosting.TransferPayment || order.TransferReceived)))
            .OrderBy(order => order.OrderDate)
            .ThenBy(order => order.Id)
            .Select(order => new
            {
                order.Id,
                order.OrderNumber,
                order.Channel,
                order.CustomerName,
                order.City,
                order.District,
                order.CargoTrackingCode,
                order.DeliveryMethod,
                CarrierName = order.Carrier != null ? order.Carrier.Name : null,
                order.WantGiftPackage,
                order.GiftNote,
                order.InvoiceType,
                order.TaxId,
                order.CompanyTitle,
                Lines = order.Lines.Select(line => new PackingLabelLineDto
                {
                    Name = line.StockCard.Name,
                    Quantity = line.Quantity
                }).ToList()
            })
            .ToListAsync(cancellationToken);

        return orders.Select(order => new PackingLabelDto
        {
            Id = order.Id,
            OrderNumber = order.OrderNumber,
            Channel = order.Channel,
            CustomerName = order.CustomerName,
            City = order.City,
            District = order.District,
            CargoTrackingCode = order.CargoTrackingCode,
            DeliveryMethod = order.DeliveryMethod,
            CarrierName = order.CarrierName,
            WantGiftPackage = order.WantGiftPackage,
            GiftNote = order.GiftNote,
            InvoiceType = order.InvoiceType,
            TaxId = order.TaxId,
            CompanyTitle = order.CompanyTitle,
            Lines = order.Lines
        }).ToList();
    }
}
