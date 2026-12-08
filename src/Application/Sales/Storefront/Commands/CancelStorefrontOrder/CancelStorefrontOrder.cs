using Tasko.Application.Common.Interfaces;
using Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;
using Tasko.Application.Sales.Storefront.Queries.TrackStorefrontOrder;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;
using Tasko.Application.Sales.Storefront;

namespace Tasko.Application.Sales.Storefront.Commands.CancelStorefrontOrder;

public record CancelStorefrontOrderCommand : IRequest<StorefrontOrderTrackingDto>
{
    public string OrderNumber { get; init; } = string.Empty;

    public string Phone { get; init; } = string.Empty;
}

public class CancelStorefrontOrderCommandValidator : AbstractValidator<CancelStorefrontOrderCommand>
{
    public CancelStorefrontOrderCommandValidator()
    {
        RuleFor(command => command.OrderNumber).NotEmpty().MaximumLength(64).WithMessage("Sipariş numarası zorunludur.");
        RuleFor(command => command.Phone).NotEmpty().MaximumLength(32).WithMessage("Telefon zorunludur.");
    }
}

public class CancelStorefrontOrderCommandHandler : IRequestHandler<CancelStorefrontOrderCommand, StorefrontOrderTrackingDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IRequestHandler<IngestMarketplaceOrderCommand, MarketplaceOrderResultDto> _ingest;

    public CancelStorefrontOrderCommandHandler(
        IApplicationDbContext context,
        IRequestHandler<IngestMarketplaceOrderCommand, MarketplaceOrderResultDto> ingest)
    {
        _context = context;
        _ingest = ingest;
    }

    public async Task<StorefrontOrderTrackingDto> Handle(CancelStorefrontOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await StorefrontOrders.FindAsync(_context, request.OrderNumber, request.Phone, cancellationToken);
        var config = await _context.B2CIntegrationConfigs.AsNoTracking()
            .SingleOrDefaultAsync(item => item.CompanyId == order.CompanyId, cancellationToken);
        if (config is { AllowCustomerCancelBeforeShipment: false })
        {
            throw new ValidationException([new ValidationFailure(nameof(request.OrderNumber), "Müşteri sipariş iptali kapalı.")]);
        }

        if (order.Status != MarketplaceOrderStatus.New)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.OrderNumber), "Yalnızca henüz paketlenmemiş sipariş iptal edilebilir.")]);
        }

        await _ingest.Handle(new IngestMarketplaceOrderCommand
        {
            OrderNumber = order.OrderNumber,
            Channel = SalesChannel.B2C,
            CustomerName = order.CustomerName,
            Phone = order.Phone,
            RemoteStatus = MarketplaceOrderStatus.Cancelled,
            Lines = order.Lines.Select(line => new MarketplaceOrderLineInput
            {
                ExternalBarcode = line.ExternalBarcode,
                Quantity = line.Quantity,
                UnitPrice = line.UnitPrice
            }).ToList()
        }, cancellationToken);

        var refreshed = await StorefrontOrders.FindAsync(_context, request.OrderNumber, request.Phone, cancellationToken);
        return StorefrontOrders.ToTracking(refreshed);
    }
}
