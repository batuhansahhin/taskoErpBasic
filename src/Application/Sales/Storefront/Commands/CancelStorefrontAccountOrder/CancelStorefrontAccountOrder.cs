using Tasko.Application.Common.Security;
using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Sales.Marketplace.Commands.IngestMarketplaceOrder;
using Tasko.Application.Sales.Storefront.Queries.GetStorefrontAccountOrders;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Storefront.Commands.CancelStorefrontAccountOrder;

[PortalAuthorize(PortalAudience.StorefrontCustomer)]
public record CancelStorefrontAccountOrderCommand(int OrderId) : IRequest<StorefrontAccountOrderDto>;

public class CancelStorefrontAccountOrderCommandHandler : IRequestHandler<CancelStorefrontAccountOrderCommand, StorefrontAccountOrderDto>
{
    private readonly IPortalUser _portal;
    private readonly IApplicationDbContext _context;
    private readonly IRequestHandler<IngestMarketplaceOrderCommand, MarketplaceOrderResultDto> _ingest;

    public CancelStorefrontAccountOrderCommandHandler(
        IApplicationDbContext context,
        IRequestHandler<IngestMarketplaceOrderCommand, MarketplaceOrderResultDto> ingest,
        IPortalUser portal)
    {
        _portal = portal;
        _context = context;
        _ingest = ingest;
    }

    public async Task<StorefrontAccountOrderDto> Handle(CancelStorefrontAccountOrderCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var order = await _context.MarketplaceOrders
            .Include(item => item.Lines)
            .ThenInclude(line => line.StockCard)
            .Include(item => item.StockDocument)
            .SingleOrDefaultAsync(
                item => item.Id == request.OrderId
                    && item.CompanyId == companyId
                    && item.Channel == SalesChannel.B2C
                    && item.StorefrontCustomerId == _portal.StorefrontCustomerId,
                cancellationToken);
        Guard.Against.NotFound(request.OrderId, order);

        var config = await _context.B2CIntegrationConfigs.AsNoTracking()
            .SingleOrDefaultAsync(item => item.CompanyId == companyId, cancellationToken);
        if (config is { AllowCustomerCancelBeforeShipment: false })
        {
            throw new ValidationException([new ValidationFailure(nameof(request.OrderId), "Müşteri sipariş iptali kapalı.")]);
        }

        if (order.Status != MarketplaceOrderStatus.New)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.OrderId), "Yalnızca henüz paketlenmemiş sipariş iptal edilebilir.")]);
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

        var refreshed = await _context.MarketplaceOrders
            .AsNoTracking()
            .Include(item => item.StockDocument)
            .Include(item => item.Lines)
            .ThenInclude(line => line.StockCard)
            .SingleAsync(item => item.Id == request.OrderId, cancellationToken);
        return StorefrontAccountOrders.Map(refreshed);
    }
}
