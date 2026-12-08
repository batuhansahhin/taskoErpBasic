using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Sales.Storefront.Queries.GetB2COrders;
using Tasko.Domain.Enums;

namespace Tasko.Application.Sales.Storefront.Commands.ResolveB2CReturnRequest;

[Authorize(Roles = RoleSets.Channels)]
public record ResolveB2CReturnRequestCommand(int OrderId) : IRequest<B2COrderDto>;

public class ResolveB2CReturnRequestCommandHandler : IRequestHandler<ResolveB2CReturnRequestCommand, B2COrderDto>
{
    private readonly IApplicationDbContext _context;

    public ResolveB2CReturnRequestCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<B2COrderDto> Handle(ResolveB2CReturnRequestCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var order = await _context.MarketplaceOrders
            .Include(item => item.StockDocument)
            .Include(item => item.Lines)
            .SingleOrDefaultAsync(
                item => item.Id == request.OrderId && item.CompanyId == companyId && item.Channel == SalesChannel.B2C,
                cancellationToken);
        Guard.Against.NotFound(request.OrderId, order);
        order.ReturnRequested = false;
        order.ReturnRequestNote = null;
        order.ReturnRequestedAt = null;
        await _context.SaveChangesAsync(cancellationToken);
        return B2COrderMap.From(order);
    }
}
