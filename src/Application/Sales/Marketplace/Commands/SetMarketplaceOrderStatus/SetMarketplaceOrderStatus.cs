using Tasko.Application.Inventory;
using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Sales.Marketplace;
using Tasko.Application.Sales.ChannelSales;
using Tasko.Domain.Enums;
using Tasko.Domain.Exceptions;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Marketplace.Commands.SetMarketplaceOrderStatus;

[Authorize(Roles = RoleSets.Channels)]
public record SetMarketplaceOrderStatusCommand : IRequest
{
    public int OrderId { get; init; }

    public MarketplaceOrderStatus Status { get; init; }

    public string? CargoTrackingCode { get; init; }
}

public class SetMarketplaceOrderStatusCommandValidator : AbstractValidator<SetMarketplaceOrderStatusCommand>
{
    public SetMarketplaceOrderStatusCommandValidator()
    {
        RuleFor(command => command.OrderId).GreaterThan(0);
        RuleFor(command => command.Status).IsInEnum();
        RuleFor(command => command.CargoTrackingCode).MaximumLength(64);
    }
}

public class SetMarketplaceOrderStatusCommandHandler : IRequestHandler<SetMarketplaceOrderStatusCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly IMarketplaceStockQueue _marketplace;
    private readonly TimeProvider _timeProvider;
    private readonly IStockPostingService _stockPosting;

    public SetMarketplaceOrderStatusCommandHandler(
        IApplicationDbContext context,
        IMarketplaceStockQueue marketplace,
        TimeProvider timeProvider,
        IStockPostingService stockPosting)
    {
        _context = context;
        _marketplace = marketplace;
        _timeProvider = timeProvider;
        _stockPosting = stockPosting;
    }

    public async Task Handle(SetMarketplaceOrderStatusCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var order = await _context.MarketplaceOrders
            .Include(item => item.StockDocument!)
            .ThenInclude(document => document.Lines)
            .Include(item => item.Lines)
            .SingleOrDefaultAsync(item => item.Id == request.OrderId && item.CompanyId == companyId, cancellationToken);
        if (order is null)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.OrderId), "Sipariş bulunamadı.")]);
        }

        if (request.Status is MarketplaceOrderStatus.Packed or MarketplaceOrderStatus.Shipped
            && order.Status != MarketplaceOrderStatus.Cancelled
            && !ChannelSalePosting.IsPaymentCleared(order))
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Status), "Ödemesi alınmamış sipariş paketlenemez veya sevk edilemez.")]);
        }

        if (request.Status == MarketplaceOrderStatus.Shipped && order.StockDocument is { Status: DocumentStatus.Draft })
        {
            var barcodes = order.Lines.Select(line => line.ExternalBarcode).Distinct().ToList();
            var mappings = await _context.MarketplaceProductMappings
                .Where(item => item.CompanyId == companyId && item.Channel == order.Channel && barcodes.Contains(item.ExternalBarcode))
                .ToListAsync(cancellationToken);
            try
            {
                await MarketplaceFulfillment.PostAsync(_context, _marketplace, _stockPosting, companyId, order.StockDocument, mappings, cancellationToken);
            }
            catch (DocumentPostingException ex)
            {
                throw new ValidationException([new ValidationFailure(nameof(request.Status), ex.Message)]);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ValidationException([new ValidationFailure(nameof(request.Status), "Stok başka bir işlemle değişti. Yeniden deneyin.")]);
            }
        }
        else if (request.Status == MarketplaceOrderStatus.Cancelled && order.Status != MarketplaceOrderStatus.Cancelled)
        {
            if (order.StockDocument is { Status: DocumentStatus.Posted })
            {
                throw new ValidationException([new ValidationFailure(nameof(request.Status), "Kargolanan siparişin iptali pazaryerinden gelir ve iade fişi keser.")]);
            }

            await MarketplaceFulfillment.DiscardDraftAsync(_context, order, cancellationToken);
        }

        if (order.Status != MarketplaceOrderStatus.Cancelled)
        {
            order.Status = request.Status;
        }

        if (!string.IsNullOrWhiteSpace(request.CargoTrackingCode))
        {
            order.CargoTrackingCode = request.CargoTrackingCode.Trim();
        }

        await _context.SaveChangesAsync(cancellationToken);
    }
}
