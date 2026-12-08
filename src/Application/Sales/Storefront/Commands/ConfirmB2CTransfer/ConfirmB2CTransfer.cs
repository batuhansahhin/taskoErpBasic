using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Storefront.Commands.ConfirmB2CTransfer;

[Authorize(Roles = RoleSets.Channels)]
public record ConfirmB2CTransferCommand(int OrderId) : IRequest;

public class ConfirmB2CTransferCommandHandler : IRequestHandler<ConfirmB2CTransferCommand>
{
    private readonly IApplicationDbContext _context;

    public ConfirmB2CTransferCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(ConfirmB2CTransferCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var order = await _context.MarketplaceOrders
            .SingleOrDefaultAsync(item => item.Id == request.OrderId && item.CompanyId == companyId && item.Channel == SalesChannel.B2C, cancellationToken);
        if (order is null)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.OrderId), "Sipariş bulunamadı.")]);
        }

        if (!string.Equals(order.PaymentMethod, "Havale-EFT", StringComparison.Ordinal))
        {
            throw new ValidationException([new ValidationFailure(nameof(request.OrderId), "Bu sipariş havale ile alınmadı.")]);
        }

        order.TransferReceived = true;
        await _context.SaveChangesAsync(cancellationToken);
    }
}
