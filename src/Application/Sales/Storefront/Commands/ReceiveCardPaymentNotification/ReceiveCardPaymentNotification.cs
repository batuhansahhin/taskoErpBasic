using Tasko.Application.Common.Interfaces;
using Tasko.Application.Sales.ChannelSales;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using Microsoft.Extensions.Logging;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Storefront.Commands.ReceiveCardPaymentNotification;

/// <summary>
/// Kart sağlayıcısının (PayTR) sunucudan sunucuya ödeme bildirimi. Girişsizdir; güven imzadan gelir.
/// Siparişi "ödendi" yapan tek gerçek yol budur. Aynı bildirim tekrar gelirse sipariş ikinci kez işlenmez.
/// </summary>
public record ReceiveCardPaymentNotificationCommand(IReadOnlyDictionary<string, string> Fields) : IRequest;

public class ReceiveCardPaymentNotificationCommandHandler : IRequestHandler<ReceiveCardPaymentNotificationCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly ICardPaymentGateway _cardPayments;
    private readonly CardPaymentOutcome _outcome;
    private readonly ILogger<ReceiveCardPaymentNotificationCommandHandler> _logger;

    public ReceiveCardPaymentNotificationCommandHandler(
        IApplicationDbContext context,
        ICardPaymentGateway cardPayments,
        CardPaymentOutcome outcome,
        ILogger<ReceiveCardPaymentNotificationCommandHandler> logger)
    {
        _context = context;
        _cardPayments = cardPayments;
        _outcome = outcome;
        _logger = logger;
    }

    public async Task Handle(ReceiveCardPaymentNotificationCommand request, CancellationToken cancellationToken)
    {
        var notification = _cardPayments.VerifyNotification(request.Fields)
            ?? throw new ValidationException([new ValidationFailure("hash", "Ödeme bildirimi doğrulanamadı.")]);

        var order = await _context.MarketplaceOrders
            .Include(item => item.Lines)
            .SingleOrDefaultAsync(item => item.Channel == SalesChannel.B2C && item.PaymentToken == notification.Token, cancellationToken);
        if (order is null)
        {
            // İmzalı ama bilinmeyen sipariş: tekrar gönderilmesin diye kabul edilir, kayda geçer.
            _logger.LogWarning("Ödeme bildirimi bilinmeyen sipariş için geldi (merchant_oid {Token}).", notification.Token);
            return;
        }

        if (order.PaymentStatus is PaymentStatus.Paid or PaymentStatus.Failed)
        {
            if (order.PaymentStatus == PaymentStatus.Failed && notification.Success)
            {
                _logger.LogError("Zaman aşımıyla iptal edilen siparişe başarılı ödeme bildirimi geldi: {OrderNumber}. Ödeme PayTR panelinden iade edilmeli.", order.OrderNumber);
            }

            return;
        }

        if (notification.Success && notification.PaymentAmountKurus != ToKurus(ChannelSalePosting.Total(order)))
        {
            // Tutar tutmuyorsa ödendi sayılmaz; OK dönülmez, PayTR tekrar dener ve kayıt incelenir.
            _logger.LogError("Ödeme bildirimi tutarı sipariş tutarıyla eşleşmiyor: {OrderNumber} bildirim {Kurus} kuruş.", order.OrderNumber, notification.PaymentAmountKurus);
            throw new ValidationException([new ValidationFailure("payment_amount", "Bildirim tutarı sipariş tutarıyla eşleşmiyor.")]);
        }

        if (!notification.Success)
        {
            _logger.LogInformation("Kart ödemesi başarısız: {OrderNumber} ({Reason}).", order.OrderNumber, notification.FailureReason);
        }

        await _outcome.ApplyAsync(order, notification.Success, cancellationToken);
    }

    private static long ToKurus(decimal amount) => (long)decimal.Round(amount * 100m, 0, MidpointRounding.AwayFromZero);
}
