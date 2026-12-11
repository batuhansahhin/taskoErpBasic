using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Storefront.Queries.TrackStorefrontOrder;

public record TrackStorefrontOrderQuery : IRequest<StorefrontOrderTrackingDto>
{
    public string OrderNumber { get; init; } = string.Empty;

    public string Phone { get; init; } = string.Empty;
}

public class StorefrontOrderLineDto
{
    public string Name { get; init; } = string.Empty;

    public decimal Quantity { get; init; }

    public decimal UnitPrice { get; init; }
}

public class StorefrontOrderStageDto
{
    public string Key { get; init; } = string.Empty;

    public string Label { get; init; } = string.Empty;

    public bool Done { get; init; }

    public bool Current { get; init; }
}

public class StorefrontOrderTrackingDto
{
    public string OrderNumber { get; init; } = string.Empty;

    public string Status { get; init; } = string.Empty;

    public string StatusKey { get; init; } = string.Empty;

    public string? CargoTrackingCode { get; init; }

    public DeliveryMethod DeliveryMethod { get; init; }

    public string? CarrierName { get; init; }

    /// <summary>Taşıyıcının takip linki; takip kodu ve link kalıbı varsa dolar.</summary>
    public string? TrackingUrl { get; init; }

    public decimal ShippingFee { get; init; }

    public decimal Total { get; init; }

    public bool CanCancel { get; init; }

    /// <summary>Siparişin e-arşiv faturası kesilmişse numarası ve anahtarlı PDF linki.</summary>
    public string? InvoiceNo { get; init; }

    public string? InvoicePdfUrl { get; init; }

    public IReadOnlyList<StorefrontOrderStageDto> Stages { get; init; } = [];

    public IReadOnlyList<StorefrontOrderLineDto> Lines { get; init; } = [];
}

public class TrackStorefrontOrderQueryValidator : AbstractValidator<TrackStorefrontOrderQuery>
{
    public TrackStorefrontOrderQueryValidator()
    {
        RuleFor(query => query.OrderNumber).NotEmpty().MaximumLength(64).WithMessage("Sipariş numarası zorunludur.");
        RuleFor(query => query.Phone).NotEmpty().MaximumLength(32).WithMessage("Telefon zorunludur.");
    }
}

public class TrackStorefrontOrderQueryHandler : IRequestHandler<TrackStorefrontOrderQuery, StorefrontOrderTrackingDto>
{
    private readonly IApplicationDbContext _context;

    public TrackStorefrontOrderQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<StorefrontOrderTrackingDto> Handle(TrackStorefrontOrderQuery request, CancellationToken cancellationToken)
    {
        var order = await StorefrontOrders.FindAsync(_context, request.OrderNumber, request.Phone, cancellationToken);
        return StorefrontOrders.ToTracking(order);
    }
}

internal static class StorefrontOrders
{
    public static async Task<Domain.Entities.MarketplaceOrder> FindAsync(
        IApplicationDbContext context,
        string orderNumber,
        string phone,
        CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(context, cancellationToken);
        var number = orderNumber.Trim();
        var digits = Digits(phone);
        var order = await context.MarketplaceOrders
            .Include(item => item.Lines)
            .ThenInclude(line => line.StockCard)
            .Include(item => item.Carrier)
            .Include(item => item.StockDocument)
            .SingleOrDefaultAsync(
                item => item.CompanyId == companyId && item.Channel == SalesChannel.B2C && item.OrderNumber == number,
                cancellationToken);
        if (order is null || digits.Length == 0 || Digits(order.Phone) != digits)
        {
            throw new ValidationException([new ValidationFailure(nameof(TrackStorefrontOrderQuery.OrderNumber), "Sipariş bulunamadı.")]);
        }

        return order;
    }

    /// <summary>Fatura yalnız kesilmiş ve PDF linki olan satışta gösterilir.</summary>
    public static string? InvoiceNo(Domain.Entities.MarketplaceOrder order) =>
        order.StockDocument is { IsInvoiced: true, InvoicePdfUrl: not null } document ? document.InvoiceNo : null;

    public static string? InvoicePdfUrl(Domain.Entities.MarketplaceOrder order) =>
        order.StockDocument is { IsInvoiced: true } document ? document.InvoicePdfUrl : null;

    public static StorefrontOrderTrackingDto ToTracking(Domain.Entities.MarketplaceOrder order)
    {
        var goods = order.Lines.Sum(line => line.Quantity * line.UnitPrice);
        return new StorefrontOrderTrackingDto
        {
            OrderNumber = order.OrderNumber,
            Status = Label(order.Status),
            StatusKey = order.Status.ToString(),
            CargoTrackingCode = order.CargoTrackingCode,
            DeliveryMethod = order.DeliveryMethod,
            CarrierName = order.Carrier?.Name,
            TrackingUrl = order.Carrier?.TrackingUrl(order.CargoTrackingCode),
            ShippingFee = order.ShippingFee,
            Total = goods - order.DiscountAmount + order.ShippingFee,
            CanCancel = order.Status == MarketplaceOrderStatus.New,
            InvoiceNo = InvoiceNo(order),
            InvoicePdfUrl = InvoicePdfUrl(order),
            Stages = Stages(order.Status),
            Lines = order.Lines.Select(line => new StorefrontOrderLineDto
            {
                Name = line.StockCard?.Name ?? line.ExternalBarcode,
                Quantity = line.Quantity,
                UnitPrice = line.UnitPrice
            }).ToList()
        };
    }

    public static IReadOnlyList<StorefrontOrderStageDto> Stages(MarketplaceOrderStatus status)
    {
        if (status == MarketplaceOrderStatus.Cancelled)
        {
            return
            [
                new StorefrontOrderStageDto { Key = "New", Label = "Alındı", Done = true, Current = false },
                new StorefrontOrderStageDto { Key = "Cancelled", Label = "İptal", Done = true, Current = true }
            ];
        }

        var keys = new[]
        {
            (MarketplaceOrderStatus.New, "Alındı"),
            (MarketplaceOrderStatus.Packed, "Hazırlanıyor"),
            (MarketplaceOrderStatus.Shipped, "Kargolandı")
        };
        var currentIndex = status switch
        {
            MarketplaceOrderStatus.Packed => 1,
            MarketplaceOrderStatus.Shipped => 2,
            _ => 0
        };
        return keys.Select((item, index) => new StorefrontOrderStageDto
        {
            Key = item.Item1.ToString(),
            Label = item.Item2,
            Done = index <= currentIndex,
            Current = index == currentIndex
        }).ToList();
    }

    public static string Digits(string? value)
    {
        var digits = new string((value ?? string.Empty).Where(char.IsDigit).ToArray());
        return digits.TrimStart('0');
    }

    public static string Label(MarketplaceOrderStatus status) => status switch
    {
        MarketplaceOrderStatus.New => "Yeni",
        MarketplaceOrderStatus.Packed => "Paketlendi",
        MarketplaceOrderStatus.Shipped => "Kargolandı",
        MarketplaceOrderStatus.Cancelled => "İptal",
        _ => status.ToString()
    };
}
