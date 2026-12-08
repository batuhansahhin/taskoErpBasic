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
        RuleFor(command => command)
            .Must(command => !string.IsNullOrWhiteSpace(command.Token) || command.OrderId is > 0)
            .WithMessage("Ödeme jetonu veya sipariş gerekli.");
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
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var orderId = request.OrderId;
        var token = request.Token;
        var order = await _context.MarketplaceOrders
            .SingleOrDefaultAsync(item =>
                item.CompanyId == companyId
                && item.Channel == SalesChannel.B2C
                && ((orderId != null && item.Id == orderId)
                    || (token != null && token != "" && item.PaymentToken == token)),
                cancellationToken);
        if (order is null)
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
            new CardPaymentCallback(order.PaymentToken ?? request.Token ?? string.Empty, request.Status ?? "success", request.ProviderReference),
            cancellationToken);
        order.PaymentStatus = result.Success ? PaymentStatus.Paid : PaymentStatus.Failed;
        await _context.SaveChangesAsync(cancellationToken);
        return new CompleteCardPaymentResult(order.Id, order.OrderNumber, order.PaymentStatus, result.Message);
    }
}
