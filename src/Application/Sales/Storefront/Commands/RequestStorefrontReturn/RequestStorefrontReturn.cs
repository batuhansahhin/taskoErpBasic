using Tasko.Application.Common.Security;
using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Sales.Storefront.Queries.GetStorefrontAccountOrders;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Storefront.Commands.RequestStorefrontReturn;

[PortalAuthorize(PortalAudience.StorefrontCustomer)]
public record RequestStorefrontReturnCommand : IRequest<StorefrontAccountOrderDto>
{
    public int OrderId { get; init; }

    public string? Note { get; init; }
}

public class RequestStorefrontReturnCommandValidator : AbstractValidator<RequestStorefrontReturnCommand>
{
    public RequestStorefrontReturnCommandValidator()
    {
        RuleFor(command => command.OrderId).GreaterThan(0);
        RuleFor(command => command.Note).MaximumLength(300);
    }
}

public class RequestStorefrontReturnCommandHandler : IRequestHandler<RequestStorefrontReturnCommand, StorefrontAccountOrderDto>
{
    private readonly IPortalUser _portal;
    private readonly IApplicationDbContext _context;

    public RequestStorefrontReturnCommandHandler(IApplicationDbContext context, IPortalUser portal)
    {
        _portal = portal;
        _context = context;
    }

    public async Task<StorefrontAccountOrderDto> Handle(RequestStorefrontReturnCommand request, CancellationToken cancellationToken)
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

        if (order.Status is not (MarketplaceOrderStatus.Packed or MarketplaceOrderStatus.Shipped))
        {
            throw new ValidationException([new ValidationFailure(nameof(request.OrderId), "İade talebi yalnızca paketlenmiş veya kargolanmış siparişlerde açılabilir.")]);
        }

        if (order.ReturnRequested)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.OrderId), "Bu sipariş için iade talebi zaten var.")]);
        }

        order.ReturnRequested = true;
        order.ReturnRequestNote = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        order.ReturnRequestedAt = DateTimeOffset.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return StorefrontAccountOrders.Map(order);
    }
}
