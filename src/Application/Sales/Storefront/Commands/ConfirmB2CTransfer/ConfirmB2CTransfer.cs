using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Finance.FinanceDocuments;
using Tasko.Application.Parties;
using Tasko.Application.Sales.ChannelSales;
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
    private readonly IPartyLedgerService _ledger;
    private readonly IFinancePostingService _financePosting;
    private readonly TimeProvider _time;

    public ConfirmB2CTransferCommandHandler(
        IApplicationDbContext context, IPartyLedgerService ledger, IFinancePostingService financePosting, TimeProvider time)
    {
        _context = context;
        _ledger = ledger;
        _financePosting = financePosting;
        _time = time;
    }

    public async Task Handle(ConfirmB2CTransferCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var order = await _context.MarketplaceOrders
            .Include(item => item.Lines)
            .SingleOrDefaultAsync(item => item.Id == request.OrderId && item.CompanyId == companyId && item.Channel == SalesChannel.B2C, cancellationToken);
        if (order is null)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.OrderId), "Sipariş bulunamadı.")]);
        }

        if (!string.Equals(order.PaymentMethod, "Havale-EFT", StringComparison.Ordinal))
        {
            throw new ValidationException([new ValidationFailure(nameof(request.OrderId), "Bu sipariş havale ile alınmadı.")]);
        }

        if (order.Status == MarketplaceOrderStatus.Cancelled)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.OrderId), "İptal edilmiş siparişin havalesi onaylanamaz.")]);
        }

        // Onay: havale alındı + satış cariye, tahsilat vitrin bankasına (Gelen Havale) tek transaction'da.
        await _context.ExecuteInTransactionAsync(async token =>
        {
            order.TransferReceived = true;
            await ChannelSalePosting.RecordAsync(_context, _ledger, _financePosting, order, collect: true, _time.GetUtcNow(), token);
            await _context.SaveChangesAsync(token);
        }, cancellationToken);
    }
}
