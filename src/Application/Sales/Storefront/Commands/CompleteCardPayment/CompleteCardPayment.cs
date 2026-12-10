using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.Storefront.Commands.CompleteCardPayment;

public record CompleteCardPaymentCommand : IRequest<CompleteCardPaymentResult>
{
    public string? Token { get; init; }

    public int? OrderId { get; init; }

    public string? Status { get; init; }

    public string? ProviderReference { get; init; }
}

public record CompleteCardPaymentResult(int OrderId, string OrderNumber, PaymentStatus PaymentStatus, string? Message);

public class CompleteCardPaymentCommandValidator : AbstractValidator<CompleteCardPaymentCommand>
{
    public CompleteCardPaymentCommandValidator()
    {
        RuleFor(command => command.Token)
            .NotEmpty()
            .WithMessage("Ödeme jetonu gerekli.");
    }
}

public class CompleteCardPaymentCommandHandler : IRequestHandler<CompleteCardPaymentCommand, CompleteCardPaymentResult>
{
    private readonly IApplicationDbContext _context;
    private readonly ICardPaymentGateway _cardPayments;

    public CompleteCardPaymentCommandHandler(IApplicationDbContext context, ICardPaymentGateway cardPayments)
    {
        _context = context;
        _cardPayments = cardPayments;
    }

    public async Task<CompleteCardPaymentResult> Handle(CompleteCardPaymentCommand request, CancellationToken cancellationToken)
    {
        // Girişsiz uç: gerçek modda siparişi "ödendi" yapan tek yol sağlayıcının imzalı bildirimidir.
        if (!_cardPayments.IsDemoMode)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Token), "Kart ödemesi ödeme sağlayıcısının bildirimiyle onaylanır.")]);
        }

        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var token = request.Token!.Trim();
        var order = await _context.MarketplaceOrders
            .SingleOrDefaultAsync(item =>
                item.CompanyId == companyId
                && item.Channel == SalesChannel.B2C
                && item.PaymentToken == token,
                cancellationToken);
        if (order is null || (request.OrderId is int orderId && order.Id != orderId))
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Token), "Sipariş bulunamadı.")]);
        }

        if (order.PaymentStatus == PaymentStatus.Paid)
        {
            return new CompleteCardPaymentResult(order.Id, order.OrderNumber, order.PaymentStatus, "Ödeme zaten alındı.");
        }

        if (!string.Equals(order.PaymentMethod, "Kredi Kartı", StringComparison.Ordinal))
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Token), "Sipariş kart ödemesi değil.")]);
        }

        var result = await _cardPayments.CompleteAsync(
            new CardPaymentCallback(token, request.Status ?? string.Empty, request.ProviderReference),
            cancellationToken);
        order.PaymentStatus = result.Success ? PaymentStatus.Paid : PaymentStatus.Failed;
        await _context.SaveChangesAsync(cancellationToken);
        return new CompleteCardPaymentResult(order.Id, order.OrderNumber, order.PaymentStatus, result.Message);
    }
}
