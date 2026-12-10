using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Sales.ChannelSales;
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
    private readonly CardPaymentOutcome _outcome;

    public CompleteCardPaymentCommandHandler(IApplicationDbContext context, ICardPaymentGateway cardPayments, CardPaymentOutcome outcome)
    {
        _context = context;
        _cardPayments = cardPayments;
        _outcome = outcome;
    }

    public async Task<CompleteCardPaymentResult> Handle(CompleteCardPaymentCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var token = request.Token!.Trim();
        var order = await _context.MarketplaceOrders
            .Include(item => item.Lines)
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

        // Girişsiz uç: gerçek modda siparişi "ödendi" yapan tek yol sağlayıcının imzalı bildirimidir.
        // Dönüş sayfası burada yalnız durumu okur; hiçbir şey değiştirmez.
        if (!_cardPayments.IsDemoMode)
        {
            return new CompleteCardPaymentResult(order.Id, order.OrderNumber, order.PaymentStatus, order.PaymentStatus switch
            {
                PaymentStatus.Pending => "Ödeme onayı bekleniyor.",
                PaymentStatus.Failed => "Kart ödemesi başarısız.",
                _ => null
            });
        }

        if (!string.Equals(order.PaymentMethod, "Kredi Kartı", StringComparison.Ordinal))
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Token), "Sipariş kart ödemesi değil.")]);
        }

        var result = await _cardPayments.CompleteAsync(
            new CardPaymentCallback(token, request.Status ?? string.Empty, request.ProviderReference),
            cancellationToken);
        await _outcome.ApplyAsync(order, result.Success, cancellationToken);
        return new CompleteCardPaymentResult(order.Id, order.OrderNumber, order.PaymentStatus, result.Message);
    }
}
